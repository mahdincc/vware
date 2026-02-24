request :

Method: GET
URL
https://www.google.com/recaptcha/api.js
Headers
Accept:
*/*
Accept-Encoding:
gzip, deflate, br, zstd
Accept-Language:
en-US,en;q=0.9
Connection:
keep-alive
Host:
www.google.com
Referer:
https://moboniaz.com/
sec-ch-ua:
"Not:A-Brand";v="99", "Google Chrome";v="145", "Chromium";v="145"
sec-ch-ua-mobile:
?0
sec-ch-ua-platform:
"Windows"
Sec-Fetch-Dest:
script
Sec-Fetch-Mode:
no-cors
Sec-Fetch-Site:
cross-site
Sec-Fetch-Storage-Access:
active
User-Agent:
Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/145.0.0.0 Safari/537.36
X-Browser-Channel:
stable
X-Browser-Copyright:
Copyright 2026 Google LLC. All Rights reserved.
X-Browser-Validation:
xxrIX3dZRZi19rZl4YpAY8HN4/I=
X-Browser-Year:
2026
X-Client-Data:
CMD6ygE=

response :

Status: 200 OK
Headers
Alt-Svc:
h3=":443"; ma=2592000,h3-29=":443"; ma=2592000
Cache-Control:
private, max-age=300
Content-Encoding:
gzip
Content-Type:
text/javascript; charset=utf-8
Cross-Origin-Opener-Policy-Report-Only:
same-origin; report-to="coop_38fac9d5b82543fc4729580d18ff2d3d"
Cross-Origin-Resource-Policy:
cross-origin
Date:
Mon, 23 Feb 2026 14:46:44 GMT
Expires:
Mon, 23 Feb 2026 14:46:44 GMT
Report-To:
{"group":"coop_38fac9d5b82543fc4729580d18ff2d3d","max_age":2592000,"endpoints":[{"url":"https://csp.withgoogle.com/csp/report-to/38fac9d5b82543fc4729580d18ff2d3d"}]}
Server:
ESF
Transfer-Encoding:
chunked
X-Content-Type-Options:
nosniff
X-Frame-Options:
SAMEORIGIN
X-XSS-Protection:
0

response body :

/* PLEASE DO NOT COPY AND PASTE THIS CODE. */
(function() {
  var w = window,
    C = '___grecaptcha_cfg',
    cfg = w[C] = w[C] || {},
    N = 'grecaptcha';
  var gr = w[N] = w[N] || {};
  gr.ready = gr.ready || function(f) {
    (cfg['fns'] = cfg['fns'] || []).push(f);
  };
  w['__recaptcha_api'] = 'https://www.google.com/recaptcha/api2/';
  (cfg['render'] = cfg['render'] || []).push('onload');
  (cfg['clr'] = cfg['clr'] || []).push('true');
  (cfg['anchor-ms'] = cfg['anchor-ms'] || []).push(20000);
  (cfg['execute-ms'] = cfg['execute-ms'] || []).push(30000);
  w['__google_recaptcha_client'] = true;
  var d = document,
    po = d.createElement('script');
  po.type = 'text/javascript';
  po.async = true;
  po.charset = 'utf-8';
  var v = w.navigator,
    m = d.createElement('meta');
  m.httpEquiv = 'origin-trial';
  m.content = 'A7vZI3v+Gz7JfuRolKNM4Aff6zaGuT7X0mf3wtoZTnKv6497cVMnhy03KDqX7kBz/q/iidW7srW31oQbBt4VhgoAAACUeyJvcmlnaW4iOiJodHRwczovL3d3dy5nb29nbGUuY29tOjQ0MyIsImZlYXR1cmUiOiJEaXNhYmxlVGhpcmRQYXJ0eVN0b3JhZ2VQYXJ0aXRpb25pbmczIiwiZXhwaXJ5IjoxNzU3OTgwODAwLCJpc1N1YmRvbWFpbiI6dHJ1ZSwiaXNUaGlyZFBhcnR5Ijp0cnVlfQ==';
  if (v && v.cookieDeprecationLabel) {
    v.cookieDeprecationLabel.getValue().then(function(l) {
      if (l !== 'treatment_1.1' && l !== 'treatment_1.2' && l !== 'control_1.1') {
        d.head.prepend(m);
      }
    });
  } else {
    d.head.prepend(m);
  }
  po.src = 'https://www.gstatic.com/recaptcha/releases/P8cyHPrXODVy7ASorEhMUv3P/recaptcha__en.js';
  po.crossOrigin = 'anonymous';
  po.integrity = 'sha384-uD0YtAArg/ej0jKYTvhzkIn6oIvkll38xPkpqRP7LGAWVL2cYhGBpMNwLbDmTICL';
  var e = d.querySelector('script[nonce]'),
    n = e && (e['nonce'] || e.getAttribute('nonce'));
  if (n) {
    po.setAttribute('nonce', n);
  }
  var s = d.getElementsByTagName('script')[0];
  s.parentNode.insertBefore(po, s);
})();