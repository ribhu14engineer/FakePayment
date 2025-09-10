using System.Security.Cryptography;
using System.Text;

namespace IdempotentDemo
{
    public class IdempotencyMiddleware
    {
        private readonly RequestDelegate _next;
        public IdempotencyMiddleware(RequestDelegate next) => _next = next;

        public async Task Invoke(HttpContext ctx, AppDb db)
        {
            if (!(HttpMethods.IsPost(ctx.Request.Method) ||
                HttpMethods.IsPut(ctx.Request.Method) ||
                HttpMethods.IsPatch(ctx.Request.Method)))
            {
                await _next(ctx);
                return;
            }

            if (!ctx.Request.Headers.TryGetValue("Idempotency-Key", out var key) || string.IsNullOrEmpty(key)) 
            {
                ctx.Response.StatusCode = StatusCodes.Status400BadRequest;
                await ctx.Response.WriteAsJsonAsync(new { error = "Missing Idempotency-Key header." });
                return;
            }

            if (!Guid.TryParse(ctx.Request.Headers["Merchant-Id"], out var merchantId))
            {
                ctx.Response.StatusCode= StatusCodes.Status400BadRequest;
                await ctx.Response.WriteAsJsonAsync(new { error = "Invalid or Missing merchant Id" });
                return;
            }

            ctx.Request.EnableBuffering();
            string body;
            using(var reader = new StreamReader(ctx.Request.Body, Encoding.UTF8, leaveOpen: true))
            {
                body = await reader.ReadToEndAsync();
                ctx.Request.Body.Position = 0;
            }

            var raw = $"{ctx.Request.Method}|{ctx.Request.Path}|{body}";
            var fingerprint = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(raw)));

            var existing = await db.IdempotencyRecords.FindAsync(merchantId, key.ToString());

            if (existing != null) 
            {
                if (!string.Equals(existing.RequestFingerprint, fingerprint, StringComparison.Ordinal))
                {
                    ctx.Response.StatusCode = StatusCodes.Status422UnprocessableEntity;
                    await ctx.Response.WriteAsJsonAsync(new { error = "Idempotency-Key reused with a different body." });
                    return;
                }

                if (existing.Status == 0) // in-progress
                {
                    ctx.Response.StatusCode = StatusCodes.Status409Conflict;
                    await ctx.Response.WriteAsJsonAsync(new { message = "Request is still processing." });
                    return;
                }

                // Done: replay cached response
                ctx.Response.StatusCode = existing.ResponseStatus ?? 200;
                var cached = existing.ResponseBodyJson;
                if (!string.IsNullOrEmpty(cached))
                {
                    ctx.Response.ContentType = "application/json; charset=utf-8";
                    await ctx.Response.WriteAsync(cached);
                }
                return;
            }

            db.IdempotencyRecords.Add(new IdempotencyRecord
            {
                MerchantId = merchantId,
                IdempotencyKey = key!,
                RequestFingerprint = fingerprint,
                Status = 0
            });
            await db.SaveChangesAsync();

            // Capture downstream response
            var originalBody = ctx.Response.Body;
            await using var buffer = new MemoryStream();
            ctx.Response.Body = buffer;

            try
            {
                await _next(ctx); // run the endpoint

                // Cache the response
                buffer.Position = 0;
                var text = await new StreamReader(buffer).ReadToEndAsync();
                buffer.Position = 0;

                var rec = await db.IdempotencyRecords.FindAsync(merchantId, key.ToString());
                if (rec is not null)
                {
                    rec.Status = 1;
                    rec.ResponseStatus = ctx.Response.StatusCode;
                    rec.ResponseBodyJson = text;
                    rec.UpdatedAt = DateTime.UtcNow;
                    await db.SaveChangesAsync();
                }

                await buffer.CopyToAsync(originalBody);
            }
            catch
            {
                // Optionally mark failed; leaving as in-progress forces client to retry later
                throw;
            }
            finally
            {
                ctx.Response.Body = originalBody;
            }
        }
    }
}
