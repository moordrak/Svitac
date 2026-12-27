using System.Diagnostics;
using System.Numerics;
using System.Runtime.InteropServices;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DXGI;
using Vortice.Mathematics;

namespace Svitac.Scenes;

/// <summary>
/// Vrijednosti boja koje pozadina dobiva od SVITCA (iste kao za video): matrica boja 3×4 i obojenje.
/// </summary>
public struct SceneColors
{
    public float[] Matrix;          // 12 vrijednosti, red po red (m0 m1 m2 t)
    public float TintR, TintG, TintB, TintAmount;
    /// <summary>Jačina basa 0..1 (za scene koje pulsiraju uz glazbu).</summary>
    public float Bass;
    /// <summary>Korisnikove postavke scene (do 4, 1 = zadano); null = zadane vrijednosti scene.</summary>
    public float[] Opt;

    public static SceneColors Identity => new()
    {
        Matrix = new float[] { 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0 },
        TintR = 1, TintG = 1, TintB = 1
    };
}

/// <summary>
/// Crtanje generirane pozadine na grafičkoj kartici (Direct3D 11): pozadinski shader preko cijele slike,
/// vektorski sloj (trokuti, linije, točke) s MSAA zaglađivanjem, sloj sjaja s Gaussovim zamućenjem
/// i završni prolaz koji primijeni boje efekta (ista matrica boja kao za video).
/// </summary>
public sealed class SceneGpu : IDisposable
{
    public const int Msaa = 4;
    private readonly ID3D11Device _dev;
    private readonly ID3D11DeviceContext _ctx;
    public string AdapterName { get; }
    public bool IsWarp { get; }

    private ID3D11VertexShader _vsFull, _vsVec;
    private ID3D11PixelShader _psVec, _psDown, _psBlur;
    private ID3D11InputLayout _vecLayout;
    private ID3D11Buffer _cbFrame, _cbData, _cbBlur, _vb;
    private int _vbBytes;
    private ID3D11SamplerState _linClamp, _linWrap;
    private ID3D11BlendState _blendOpaque, _blendOver, _blendAdd;
    private ID3D11RasterizerState _raster;

    // ciljevi crtanja
    private int _w, _h;
    private ID3D11Texture2D _mainMs, _glowMs, _main, _glow, _half, _halfB, _quart, _quartB;
    private ID3D11RenderTargetView _mainMsRtv, _glowMsRtv, _halfRtv, _halfBRtv, _quartRtv, _quartBRtv;
    private ID3D11ShaderResourceView _mainSrv, _glowSrv, _halfSrv, _halfBSrv, _quartSrv, _quartBSrv;

    // shaderi i slike scene
    private string _sceneId;
    private Scene _scene;
    private ID3D11PixelShader _psBg, _psPost;
    private readonly List<ID3D11ShaderResourceView> _sceneTex = new();

    public SceneGpu(bool warp)
    {
        var levels = new[] { FeatureLevel.Level_11_0, FeatureLevel.Level_10_1, FeatureLevel.Level_10_0 };
        var flags = DeviceCreationFlags.BgraSupport;
        D3D11.D3D11CreateDevice(null, warp ? DriverType.Warp : DriverType.Hardware, flags, levels, out _dev, out _ctx).CheckError();
        IsWarp = warp;
        try
        {
            using var dxgi = _dev.QueryInterface<IDXGIDevice>();
            using var adapter = dxgi.GetAdapter();
            AdapterName = adapter.Description.Description;
        }
        catch { AdapterName = warp ? "WARP" : "?"; }
        CreateShared();
    }

    public ID3D11Device Device => _dev;

    private static byte[] Compile(string src, string entry, string profile) => ShaderCompiler.Compile(src, entry, profile);

    private void CreateShared()
    {
        string common = SceneShaders.Common;
        var vsFull = Compile(common, "VSFull", "vs_4_0");
        _vsFull = _dev.CreateVertexShader(vsFull);
        var vsVec = Compile(common, "VSVec", "vs_4_0");
        _vsVec = _dev.CreateVertexShader(vsVec);
        _psVec = _dev.CreatePixelShader(Compile(common, "PSVec", "ps_4_0"));
        _psDown = _dev.CreatePixelShader(Compile(common, "PSDown", "ps_4_0"));
        _psBlur = _dev.CreatePixelShader(Compile(common, "PSBlur", "ps_4_0"));
        _vecLayout = _dev.CreateInputLayout(new[]
        {
            new InputElementDescription("POSITION", 0, Format.R32G32_Float, 0, 0),
            new InputElementDescription("COLOR", 0, Format.R32G32B32A32_Float, 8, 0),
        }, vsVec);
        _cbFrame = _dev.CreateBuffer(new BufferDescription(FrameConsts.Size, BindFlags.ConstantBuffer, ResourceUsage.Dynamic, CpuAccessFlags.Write));
        _cbData = _dev.CreateBuffer(new BufferDescription(SceneData.Count * 16, BindFlags.ConstantBuffer, ResourceUsage.Dynamic, CpuAccessFlags.Write));
        _cbBlur = _dev.CreateBuffer(new BufferDescription(16, BindFlags.ConstantBuffer, ResourceUsage.Dynamic, CpuAccessFlags.Write));
        _linClamp = _dev.CreateSamplerState(SamplerDescription.LinearClamp);
        _linWrap = _dev.CreateSamplerState(SamplerDescription.LinearWrap);
        _blendOpaque = _dev.CreateBlendState(BlendDescription.Opaque);
        _blendOver = _dev.CreateBlendState(BlendDescription.AlphaBlend);       // premultiplicirano: One, InvSrcAlpha
        _blendAdd = _dev.CreateBlendState(new BlendDescription(Blend.One, Blend.One));   // čisto zbrajanje (alfa se ne gleda)
        _raster = _dev.CreateRasterizerState(new RasterizerDescription(CullMode.None, FillMode.Solid) { MultisampleEnable = true, AntialiasedLineEnable = false });
    }

    /// <summary>Pripremi shadere i slike scene (jednom po sceni).</summary>
    public void LoadScene(Scene scene)
    {
        if (_sceneId == scene.Id && ReferenceEquals(_scene, scene)) return;
        if (_scene is IGpuScene old && !ReferenceEquals(old, scene)) old.ReleaseGpu();
        _scene = scene;
        if (_sceneId == scene.Id) return;
        _psBg?.Dispose(); _psPost?.Dispose();
        foreach (var t in _sceneTex) t.Dispose();
        _sceneTex.Clear();
        string src = scene.Defines + SceneShaders.Common + "\n#line 1 \"" + scene.Id + "\"\n" + SceneShaders.Load(scene.Shader) + "\n" + SceneShaders.Tail;
        _psBg = _dev.CreatePixelShader(Compile(src, "PSBg", "ps_4_0"));
        _psPost = _dev.CreatePixelShader(Compile(src, "PSPost", "ps_4_0"));
        foreach (var name in scene.Textures)
            _sceneTex.Add(SceneTextures.Load(_dev, name, scene));
        _sceneId = scene.Id;
    }

    private void EnsureTargets(int w, int h)
    {
        if (w == _w && h == _h && _main != null) return;
        DisposeTargets();
        _w = w; _h = h;
        var fmt = Format.R16G16B16A16_Float;
        int q = SampleQuality(fmt);
        (_mainMs, _mainMsRtv) = MsTarget(w, h, fmt, q);
        (_glowMs, _glowMsRtv) = MsTarget(w, h, fmt, q);
        (_main, _, _mainSrv) = Target(w, h, fmt, false);
        (_glow, _, _glowSrv) = Target(w, h, fmt, false);
        int hw = Math.Max(1, w / 2), hh = Math.Max(1, h / 2), qw = Math.Max(1, w / 4), qh = Math.Max(1, h / 4);
        (_half, _halfRtv, _halfSrv) = Target(hw, hh, fmt, true);
        (_halfB, _halfBRtv, _halfBSrv) = Target(hw, hh, fmt, true);
        (_quart, _quartRtv, _quartSrv) = Target(qw, qh, fmt, true);
        (_quartB, _quartBRtv, _quartBSrv) = Target(qw, qh, fmt, true);
    }

    private int _msaaQuality = -2;
    private int _msaaCount = Msaa;
    private int SampleQuality(Format fmt)
    {
        if (_msaaQuality != -2) return _msaaQuality;
        try
        {
            uint q = _dev.CheckMultisampleQualityLevels(fmt, (uint)Msaa);
            _msaaQuality = q > 0 ? 0 : -1;
        }
        catch { _msaaQuality = -1; }
        if (_msaaQuality < 0) { _msaaCount = 1; _msaaQuality = 0; }
        return _msaaQuality;
    }

    private (ID3D11Texture2D, ID3D11RenderTargetView) MsTarget(int w, int h, Format fmt, int quality)
    {
        var d = new Texture2DDescription
        {
            Width = (uint)w, Height = (uint)h, MipLevels = 1, ArraySize = 1, Format = fmt,
            SampleDescription = new SampleDescription((uint)_msaaCount, (uint)quality),
            Usage = ResourceUsage.Default, BindFlags = BindFlags.RenderTarget
        };
        var t = _dev.CreateTexture2D(d);
        return (t, _dev.CreateRenderTargetView(t));
    }

    private (ID3D11Texture2D, ID3D11RenderTargetView, ID3D11ShaderResourceView) Target(int w, int h, Format fmt, bool rtv)
    {
        var d = new Texture2DDescription
        {
            Width = (uint)w, Height = (uint)h, MipLevels = 1, ArraySize = 1, Format = fmt,
            SampleDescription = new SampleDescription(1, 0),
            Usage = ResourceUsage.Default, BindFlags = BindFlags.ShaderResource | (rtv ? BindFlags.RenderTarget : BindFlags.None)
        };
        var t = _dev.CreateTexture2D(d);
        return (t, rtv ? _dev.CreateRenderTargetView(t) : null, _dev.CreateShaderResourceView(t));
    }

    private void DisposeTargets()
    {
        foreach (var x in new IDisposable[] { _mainMsRtv, _glowMsRtv, _halfRtv, _halfBRtv, _quartRtv, _quartBRtv,
                     _mainSrv, _glowSrv, _halfSrv, _halfBSrv, _quartSrv, _quartBSrv,
                     _mainMs, _glowMs, _main, _glow, _half, _halfB, _quart, _quartB })
            x?.Dispose();
        _main = null;
    }

    private unsafe void Upload<T>(ID3D11Buffer buf, ReadOnlySpan<T> data) where T : unmanaged
    {
        var m = _ctx.Map(buf, 0, MapMode.WriteDiscard, Vortice.Direct3D11.MapFlags.None);
        try
        {
            fixed (T* p = data)
                Buffer.MemoryCopy(p, (void*)m.DataPointer, data.Length * sizeof(T), data.Length * sizeof(T));
        }
        finally { _ctx.Unmap(buf, 0); }
    }

    private void SetViewport(int w, int h) => _ctx.RSSetViewport(new Viewport(0, 0, w, h, 0, 1));

    private void FullScreen(ID3D11PixelShader ps)
    {
        _ctx.IASetPrimitiveTopology(PrimitiveTopology.TriangleList);
        _ctx.IASetInputLayout(null);
        _ctx.VSSetShader(_vsFull);
        _ctx.PSSetShader(ps);
        _ctx.Draw(3, 0);
    }

    private void UnbindSrvs()
    {
        _ctx.PSSetShaderResources(0, new ID3D11ShaderResourceView[8]);
    }

    private void DrawVectors(VecList list, bool add)
    {
        if (list.Count == 0) return;
        int bytes = list.Count * VecList.Stride;
        if (_vb == null || _vbBytes < bytes)
        {
            _vb?.Dispose();
            _vbBytes = Math.Max(bytes, 1 << 20);
            _vbBytes = (_vbBytes + 0xFFFF) & ~0xFFFF;
            _vb = _dev.CreateBuffer(new BufferDescription((uint)_vbBytes, BindFlags.VertexBuffer, ResourceUsage.Dynamic, CpuAccessFlags.Write));
        }
        Upload<float>(_vb, list.Span);
        _ctx.IASetPrimitiveTopology(PrimitiveTopology.TriangleList);
        _ctx.IASetInputLayout(_vecLayout);
        _ctx.IASetVertexBuffer(0, _vb, (uint)VecList.Stride, 0);
        _ctx.VSSetShader(_vsVec);
        _ctx.PSSetShader(_psVec);
        var b = list.Blends;
        int start = 0;
        bool mode = add;
        for (int i = 0; i <= b.Count; i++)
        {
            int end = i < b.Count ? b[i].Start : list.Count;
            if (end > start)
            {
                _ctx.OMSetBlendState(mode ? _blendAdd : _blendOver);
                _ctx.Draw((uint)(end - start), (uint)start);
            }
            if (i < b.Count) { start = b[i].Start; mode = b[i].Add; }
        }
    }

    private void Blur(ID3D11ShaderResourceView src, ID3D11RenderTargetView tmpRtv, ID3D11ShaderResourceView tmpSrv,
        ID3D11RenderTargetView dstRtv, int w, int h, float radius)
    {
        SetViewport(w, h);
        // vodoravno
        Upload<float>(_cbBlur, new float[] { radius / w, 0, 0, 0 });
        _ctx.OMSetRenderTargets(tmpRtv);
        _ctx.PSSetShaderResource(0, src);
        FullScreen(_psBlur);
        _ctx.PSSetShaderResource(0, null);
        // okomito
        Upload<float>(_cbBlur, new float[] { 0, radius / h, 0, 0 });
        _ctx.OMSetRenderTargets(dstRtv);
        _ctx.PSSetShaderResource(0, tmpSrv);
        FullScreen(_psBlur);
        _ctx.PSSetShaderResource(0, null);
    }

    /// <summary>Nacrtaj jedan okvir scene u zadani cilj (stražnji spremnik prozora ili sliku za provjeru).</summary>
    public void Render(Scene scene, SceneFrame f, ID3D11RenderTargetView target, int w, int h, SceneColors colors)
    {
        LoadScene(scene);
        EnsureTargets(w, h);
        var base_ = scene.BaseList;
        var glow = scene.GlowList;
        base_.Clear(); glow.Clear();
        scene.Data.Clear();
        var o = colors.Opt ?? scene.DefaultOptions();
        scene.CurrentOptions = o;
        scene.Frame(f);

        // stalne vrijednosti
        var fc = new FrameConsts();
        fc.Set(0, w, h, 1f / w, 1f / h);
        fc.Set(1, (float)f.Time, (float)f.Loop, (float)(f.Loop * Math.PI * 2), (float)w / h);
        fc.Set(2, f.Scale, f.OffX, f.OffY, f.DesignW);
        var m = colors.Matrix ?? SceneColors.Identity.Matrix;
        fc.Set(3, m[0], m[1], m[2], m[3]);
        fc.Set(4, m[4], m[5], m[6], m[7]);
        fc.Set(5, m[8], m[9], m[10], m[11]);
        fc.Set(6, colors.TintR, colors.TintG, colors.TintB, colors.TintAmount);
        fc.Set(7, scene.GlowLayer, scene.GlowSmall, scene.GlowBig, scene.ToneMap);
        fc.Set(8, colors.Bass, f.DesignH, (float)f.Frame, scene.Param0);
        fc.Set(9, f.Rand0, f.Rand1, f.Rand2, f.Rand3);
        float O(int i) => i < o.Length ? o[i] : 1;
        fc.Set(10, O(0), O(1), O(2), O(3));
        Upload<float>(_cbFrame, fc.Values);
        Upload<Vector4>(_cbData, scene.Data.Values);

        _ctx.ClearState();
        _ctx.RSSetState(_raster);
        _ctx.VSSetConstantBuffers(0, new[] { _cbFrame, _cbData, _cbBlur });
        _ctx.PSSetConstantBuffers(0, new[] { _cbFrame, _cbData, _cbBlur });
        _ctx.PSSetSamplers(0, new[] { _linClamp, _linWrap });

        // 0) pomoćni prolazi scene u vlastite slike (npr. odraz u vodi)
        if (scene is IGpuPrepass pre) pre.PrepareGpu(_dev, _ctx, f, w, h);

        // 1) pozadina + osnovni vektorski sloj
        SetViewport(w, h);
        _ctx.OMSetRenderTargets(_mainMsRtv);
        _ctx.OMSetBlendState(_blendOpaque);
        if (_sceneTex.Count > 0) _ctx.PSSetShaderResources(4, _sceneTex.ToArray());
        FullScreen(_psBg);
        if (scene is IGpuScene gs)
        {
            gs.DrawGpu(_dev, _ctx, f, w, h);
            _ctx.RSSetState(_raster);
            _ctx.VSSetConstantBuffers(0, new[] { _cbFrame, _cbData, _cbBlur });
            _ctx.PSSetConstantBuffers(0, new[] { _cbFrame, _cbData, _cbBlur });
            _ctx.PSSetSamplers(0, new[] { _linClamp, _linWrap });
        }
        DrawVectors(base_, false);
        _ctx.ResolveSubresource(_main, 0, _mainMs, 0, Format.R16G16B16A16_Float);

        // 2) sloj sjaja
        bool hasGlow = glow.Count > 0;
        if (hasGlow || scene.BloomMain)
        {
            if (hasGlow)
            {
            _ctx.OMSetRenderTargets(_glowMsRtv);
            _ctx.ClearRenderTargetView(_glowMsRtv, new Color4(0, 0, 0, 0));
            DrawVectors(glow, !scene.GlowOver);
            _ctx.ResolveSubresource(_glow, 0, _glowMs, 0, Format.R16G16B16A16_Float);
            }
            _ctx.OMSetBlendState(_blendOpaque);
            UnbindSrvs();
            // pola veličine → malo zamućenje; četvrtina → veliko
            int hw = Math.Max(1, w / 2), hh = Math.Max(1, h / 2), qw = Math.Max(1, w / 4), qh = Math.Max(1, h / 4);
            SetViewport(hw, hh);
            _ctx.OMSetRenderTargets(_halfBRtv);
            _ctx.PSSetShaderResource(0, scene.BloomMain ? _mainSrv : _glowSrv);
            Upload<float>(_cbBlur, new float[] { 1f / w, 1f / h, scene.BloomThreshold, 0 });
            FullScreen(_psDown);
            _ctx.PSSetShaderResource(0, null);
            // PSBlur: sigma = 2 koraka; pola veličine → korak = sigma/2/2, četvrtina (dva prolaza) → sigma/4/2,83
            float sSmall = scene.SmallSigma * f.Scale / 4f, sBig = scene.BigSigma * f.Scale / 11.3f;
            Blur(_halfBSrv, _halfRtv, _halfSrv, _halfBRtv, hw, hh, Math.Max(0.5f, sSmall));
            SetViewport(qw, qh);
            _ctx.OMSetRenderTargets(_quartRtv);
            _ctx.PSSetShaderResource(0, _halfBSrv);
            Upload<float>(_cbBlur, new float[] { 1f / hw, 1f / hh, 0, 0 });
            FullScreen(_psDown);
            _ctx.PSSetShaderResource(0, null);
            Blur(_quartSrv, _quartBRtv, _quartBSrv, _quartRtv, qw, qh, Math.Max(0.5f, sBig));
            Blur(_quartSrv, _quartBRtv, _quartBSrv, _quartRtv, qw, qh, Math.Max(0.5f, sBig));
        }
        else
        {
            _ctx.ClearRenderTargetView(_halfBRtv, new Color4(0, 0, 0, 0));
            _ctx.ClearRenderTargetView(_quartRtv, new Color4(0, 0, 0, 0));
        }

        // 3) završni prolaz: spoji slojeve, boje efekta
        SetViewport(w, h);
        _ctx.OMSetRenderTargets(target);
        _ctx.OMSetBlendState(_blendOpaque);
        _ctx.PSSetShaderResources(0, new[] { _mainSrv, hasGlow ? _glowSrv : null, _halfBSrv, _quartSrv });
        if (_sceneTex.Count > 0) _ctx.PSSetShaderResources(4, _sceneTex.ToArray());
        FullScreen(_psPost);
        UnbindSrvs();
    }

    /// <summary>Za provjeru bez prozora: nacrtaj okvir u sliku i vrati BGRA piksele.</summary>
    public byte[] RenderToBytes(Scene scene, SceneFrame f, int w, int h, SceneColors colors)
    {
        var d = new Texture2DDescription
        {
            Width = (uint)w, Height = (uint)h, MipLevels = 1, ArraySize = 1, Format = Format.B8G8R8A8_UNorm,
            SampleDescription = new SampleDescription(1, 0), Usage = ResourceUsage.Default, BindFlags = BindFlags.RenderTarget
        };
        using var tex = _dev.CreateTexture2D(d);
        using var rtv = _dev.CreateRenderTargetView(tex);
        Render(scene, f, rtv, w, h, colors);
        d.Usage = ResourceUsage.Staging;
        d.BindFlags = BindFlags.None;
        d.CPUAccessFlags = CpuAccessFlags.Read;
        using var st = _dev.CreateTexture2D(d);
        _ctx.CopyResource(st, tex);
        var m = _ctx.Map(st, 0, MapMode.Read, Vortice.Direct3D11.MapFlags.None);
        var bytes = new byte[w * h * 4];
        try
        {
            for (int y = 0; y < h; y++)
                Marshal.Copy(m.DataPointer + (int)(y * m.RowPitch), bytes, y * w * 4, w * 4);
        }
        finally { _ctx.Unmap(st, 0); }
        return bytes;
    }

    private ID3D11Texture2D _rbTex, _rbStage;
    private ID3D11RenderTargetView _rbRtv;
    private int _rbW, _rbH;

    /// <summary>Kompatibilni prikaz: nacrtaj okvir i kopiraj piksele (BGRA) u dst; spremnici se čuvaju između okvira.</summary>
    public void RenderInto(Scene scene, SceneFrame f, int w, int h, SceneColors colors, byte[] dst)
    {
        if (_rbTex == null || _rbW != w || _rbH != h)
        {
            _rbRtv?.Dispose(); _rbTex?.Dispose(); _rbStage?.Dispose();
            var d = new Texture2DDescription
            {
                Width = (uint)w, Height = (uint)h, MipLevels = 1, ArraySize = 1, Format = Format.B8G8R8A8_UNorm,
                SampleDescription = new SampleDescription(1, 0), Usage = ResourceUsage.Default, BindFlags = BindFlags.RenderTarget
            };
            _rbTex = _dev.CreateTexture2D(d);
            _rbRtv = _dev.CreateRenderTargetView(_rbTex);
            d.Usage = ResourceUsage.Staging; d.BindFlags = BindFlags.None; d.CPUAccessFlags = CpuAccessFlags.Read;
            _rbStage = _dev.CreateTexture2D(d);
            _rbW = w; _rbH = h;
        }
        Render(scene, f, _rbRtv, w, h, colors);
        _ctx.CopyResource(_rbStage, _rbTex);
        var m = _ctx.Map(_rbStage, 0, MapMode.Read, Vortice.Direct3D11.MapFlags.None);
        try
        {
            for (int y = 0; y < h; y++)
                Marshal.Copy(m.DataPointer + (int)(y * m.RowPitch), dst, y * w * 4, w * 4);
        }
        finally { _ctx.Unmap(_rbStage, 0); }
    }

    public ID3D11DeviceContext Context => _ctx;

    public void Dispose()
    {
        (_scene as IGpuScene)?.ReleaseGpu();
        DisposeTargets();
        _rbRtv?.Dispose(); _rbTex?.Dispose(); _rbStage?.Dispose();
        _psBg?.Dispose(); _psPost?.Dispose();
        foreach (var t in _sceneTex) t.Dispose();
        foreach (var x in new IDisposable[] { _vsFull, _vsVec, _psVec, _psDown, _psBlur, _vecLayout, _cbFrame, _cbData, _cbBlur, _vb,
                     _linClamp, _linWrap, _blendOpaque, _blendOver, _blendAdd, _raster })
            x?.Dispose();
        _ctx?.ClearState();
        _ctx?.Flush();
        _ctx?.Dispose();
        _dev?.Dispose();
    }
}

/// <summary>Stalne vrijednosti okvira (cbuffer b0), 10 × float4.</summary>
internal struct FrameConsts
{
    public const int Regs = 11;
    public const uint Size = Regs * 16;
    public float[] Values;
    public void Set(int reg, float x, float y, float z, float w)
    {
        Values ??= new float[Regs * 4];
        Values[reg * 4] = x; Values[reg * 4 + 1] = y; Values[reg * 4 + 2] = z; Values[reg * 4 + 3] = w;
    }
}

/// <summary>Podaci scene za shader (cbuffer b1): do 1024 float4.</summary>
public sealed class SceneData
{
    public const int Count = 1024;
    public readonly Vector4[] Values = new Vector4[Count];
    public int Used;
    public void Clear() => Used = 0;
    public void Add(float x, float y = 0, float z = 0, float w = 0)
    {
        if (Used < Count) Values[Used++] = new Vector4(x, y, z, w);
    }
    public void Set(int i, float x, float y = 0, float z = 0, float w = 0)
    {
        if (i >= 0 && i < Count) { Values[i] = new Vector4(x, y, z, w); Used = Math.Max(Used, i + 1); }
    }
}

/// <summary>Trenutak koji se crta.</summary>
public struct SceneFrame
{
    /// <summary>Sekunde od pokretanja (za scene bez petlje).</summary>
    public double Time;
    /// <summary>Položaj u petlji scene 0..1.</summary>
    public double Loop;
    /// <summary>Redni broj okvira petlje kao u pregledima (za treptaje i "boil").</summary>
    public int Frame;
    /// <summary>Preslikavanje dizajna (1280×720) na ekran: x_ekran = x·Scale + OffX.</summary>
    public float Scale, OffX, OffY;
    /// <summary>Vidljiva širina i visina u jedinicama dizajna.</summary>
    public float DesignW, DesignH;
    /// <summary>Vidljivi raspon x u jedinicama dizajna (lijevi i desni rub ekrana).</summary>
    public float X0 => -OffX / Scale;
    public float X1 => X0 + DesignW;
    /// <summary>Vidljivi raspon y u jedinicama dizajna (gornji i donji rub); na uspravnom ekranu uz vodoravni ide i ispod 0 i preko 720.</summary>
    public float Y0 => -OffY / Scale;
    public float Y1 => Y0 + DesignH;
    public float Rand0, Rand1, Rand2, Rand3;

    /// <param name="shiftPx">Pomak slike udesno u pikselima (negativno = ulijevo), npr. da glavni lik dođe na drugi ekran.</param>
    /// <param name="zoom">Veličina scene (1 = dizajn 1280×720 ispunjava visinu ekrana; manje = cijela scena manja, oko sredine).</param>
    /// <param name="main">Glavni ekran unutar pozadine (pikseli crtanja): dizajn 1280×720 smjesti se na njega (visina dizajna = visina
    /// glavnog ekrana), a ostali ekrani prikazuju produžetak scene lijevo, desno, iznad i ispod. Null = cijela površina.</param>
    public static SceneFrame For(Scene s, double seconds, int w, int h, float shiftPx = 0, float zoom = 1, System.Drawing.RectangleF? main = null)
    {
        var f = new SceneFrame { Time = seconds };
        f.Loop = s.Period > 0 ? (seconds / s.Period) % 1.0 : 0;
        f.Frame = (int)Math.Floor(f.Loop * s.Frames);
        zoom = Math.Clamp(zoom, 0.25f, 2f);
        f.Scale = h / (float)Scene.DesignHeight * zoom;
        f.DesignW = w / f.Scale;
        f.DesignH = h / f.Scale;
        // dizajn 1280×720 u sredini; na širim ekranima vidi se i lijevo (x < 0) i desno (x > 1280)
        f.OffX = (w - Scene.DesignWidth * f.Scale) / 2 + shiftPx;
        // umanjena scena ostaje u sredini po visini (vidi se i iznad 0 i ispod 720)
        f.OffY = (h - Scene.DesignHeight * f.Scale) / 2;
        if (main is { Width: > 0, Height: > 0 } m)
        {
            f.Scale = m.Height / Scene.DesignHeight * zoom;
            f.DesignW = w / f.Scale;
            f.DesignH = h / f.Scale;
            f.OffX = m.X + (m.Width - Scene.DesignWidth * f.Scale) / 2 + shiftPx;
            f.OffY = m.Y + (m.Height - Scene.DesignHeight * f.Scale) / 2;
        }
        var r = new Random((int)(seconds * 12) & 0x7fffffff);
        f.Rand0 = (float)r.NextDouble(); f.Rand1 = (float)r.NextDouble(); f.Rand2 = (float)r.NextDouble(); f.Rand3 = (float)r.NextDouble();
        return f;
    }
}
