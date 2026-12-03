import { HttpInterceptorFn } from '@angular/common/http';

/**
 * Simulated JWT Auth Interceptor included intentionally for the workshop!
 *
 * Notice what happens if you send a Presigned S3 PUT request through the regular HttpClient:
 * this interceptor attaches `Authorization: Bearer ...`, which collides with AWS SigV4
 * query-string parameters (`X-Amz-Signature`) and causes MinIO/AWS S3 to return 400 Bad Request!
 *
 * Solution: Inject `HttpBackend` (`new HttpClient(inject(HttpBackend))`) when calling S3 directly.
 */
export const simulatedAuthInterceptor: HttpInterceptorFn = (req, next) => {
  const cloned = req.clone({
    setHeaders: {
      Authorization: 'Bearer workshop-demo-jwt-token',
    },
  });
  return next(cloned);
};
