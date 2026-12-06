// Samo za testiranje u okruženju bez IPv6 (npr. Linux kontejner): udp6 utičnice postaju udp4.
// Pokretanje: node --import ./test/fake-ipv4.mjs …
import dgram from "node:dgram";
import { syncBuiltinESMExports } from "node:module";
const orig = dgram.createSocket;
dgram.createSocket = function (opts, cb) {
  if (typeof opts === "string") opts = { type: opts };
  const six = opts.type === "udp6";
  const o = { ...opts, type: "udp4", reuseAddr: true }; delete o.ipv6Only;
  const s = orig.call(dgram, o, cb);
  if (six) {
    const b = s.bind.bind(s);
    s.bind = (...a) => { if (typeof a[1] === "string") a[1] = undefined; return b(...a); };
    for (const m of ["addMembership", "setMulticastInterface", "dropMembership"]) s[m] = () => {};
    const send = s.send.bind(s);
    s.send = (...a) => {
      const addrIdx = a.findIndex((x, i) => i > 0 && typeof x === "string");
      let addr = addrIdx >= 0 ? a[addrIdx] : undefined;
      if (addr && addr.startsWith("::ffff:")) { a[addrIdx] = addr.slice(7); addr = a[addrIdx]; }
      if (addr && addr.includes(":")) { const cb = a.find(x => typeof x === "function"); cb && cb(null); return; }
      return send(...a);
    };
  }
  return s;
};
syncBuiltinESMExports();
