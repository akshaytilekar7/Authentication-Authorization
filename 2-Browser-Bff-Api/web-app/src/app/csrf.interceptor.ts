import { HttpInterceptorFn } from '@angular/common/http';

// A cross-site form or image cannot set custom headers, so the BFF requires this one on /bff/api.
export const csrfInterceptor: HttpInterceptorFn = (req, next) =>
  req.url.startsWith('/bff')
    ? next(req.clone({ setHeaders: { 'X-CSRF': '1' } }))
    : next(req);
