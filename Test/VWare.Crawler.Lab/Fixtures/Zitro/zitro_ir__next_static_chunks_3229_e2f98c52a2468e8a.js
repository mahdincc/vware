request:
Method: GET
URL
https://zitro.ir/_next/static/chunks/3229.e2f98c52a2468e8a.js
Headers
Accept:
*/*
Accept-Encoding:
gzip, deflate, br, zstd
Accept-Language:
en-US,en;q=0.9
Connection:
keep-alive
Cookie:
_ym_uid=1766215679526297340; _ym_d=1766215679; _ga=GA1.1.1764900656.1766215679; _ym_isad=2; _ym_visorc=w; _ga_MZRLCYM1GC=GS2.1.s1766215679$o1$g1$t1766215899$j4$l0$h0
Host:
zitro.ir
Referer:
https://zitro.ir/shop/category-smartphone
sec-ch-ua:
"Google Chrome";v="143", "Chromium";v="143", "Not A(Brand";v="24"
sec-ch-ua-mobile:
?0
sec-ch-ua-platform:
"Windows"
Sec-Fetch-Dest:
script
Sec-Fetch-Mode:
no-cors
Sec-Fetch-Site:
same-origin
User-Agent:
Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/143.0.0.0 Safari/537.36

response:
Status: 200 OK
Headers
Alt-Svc:
h3=":443"; ma=86400
Cache-Control:
public, max-age=31536000, immutable
Connection:
keep-alive
Content-Encoding:
br
Content-Security-Policy:
upgrade-insecure-requests
Content-Type:
application/javascript; charset=UTF-8
Date:
Sat, 20 Dec 2025 07:30:57 GMT
ETag:
W/"3fb-19b35e22e60"
Last-Modified:
Fri, 19 Dec 2025 09:12:54 GMT
Strict-Transport-Security:
max-age=63072000; includeSubDomains; preload
Transfer-Encoding:
chunked
Vary:
Accept-Encoding
Vary:
Accept-Encoding
X-Content-Type-Options:
nosniff
X-Frame-Options:
SAMEORIGIN
X-XSS-Protection:
0

response body:
"use strict";
(self.webpackChunk_N_E = self.webpackChunk_N_E || []).push([
  [3229, 4060, 9541, 9920, 7800], {
    44975: function(e, n, t) {
      t.d(n, {
        Z: function() {
          return r
        }
      });
      var u = t(67294),
        r = function(e, n) {
          var t, r;
          return u.isValidElement(e) && -1 !== n.indexOf(null != (t = e.type.muiName) ? t : null == (r = e.type) || null == (r = r._payload) || null == (r = r.value) ? void 0 : r.muiName)
        }
    },
    88944: function(e, n, t) {
      var u = t(85893),
        r = t(25935),
        a = t(9008),
        l = t.n(a);
      n.Z = e => {
        let {
          data: n
        } = e;
        return (0, u.jsxs)(u.Fragment, {
          children: [n.Content && (0, u.jsxs)(u.Fragment, {
            children: [" ", (0, u.jsx)(l(), {
              children: (0, r.ZP)(n.Content || "")
            })]
          }), n.Title && (0, u.jsx)("h1", {
            className: "seo-only",
            children: n.Title
          })]
        })
      }
    },
    37576: function(e, n, t) {
      t.d(n, {
        b: function() {
          return u
        }
      });

      function u(e) {
        var n = new Date - new Date(e.date);
        return n < 6e4 ? Math.round(n / 1e3) + " ثاینه پیش" : n < 36e5 ? Math.round(n / 6e4) + " دقیقه پیش" : n < 864e5 ? Math.round(n / 36e5) + " ساعت پیش" : n < 2592e6 ? Math.round(n / 864e5) + " روز پیش" : n < 31536e6 ? Math.round(n / 2592e6) + " ماه پیش" : Math.round(n / 31536e6) + " سال پیش"
      }
    }
  }
]);
