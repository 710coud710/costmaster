using costmaster.Exceptions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace costmaster.Middleware;

public class ExceptionHandlingMiddleware(RequestDelegate next, ILogger<ExceptionHandlingMiddleware> logger, IHostEnvironment env)
{
    public async Task InvokeAsync(HttpContext ctx)
    {
        try
        {
            await next(ctx);
        }
        catch (Exception ex)
        {
            var (status, title, detail) = ex switch
            {
                NotFoundException => (404, "Not Found", ex.Message),
                ConflictException => (409, "Conflict", ex.Message),
                BadRequestException => (400, "Bad Request", ex.Message),
                BadHttpRequestException bad => (bad.StatusCode, "Bad Request", bad.Message),
                // 2601/2627: vi phạm unique index trên SQL Server
                DbUpdateException { InnerException: Microsoft.Data.SqlClient.SqlException { Number: 2601 or 2627 } }
                    => (409, "Conflict", "Dữ liệu bị trùng (vi phạm ràng buộc duy nhất)."),
                _ => (500, "Internal Server Error", env.IsDevelopment() ? ex.ToString() : "Đã xảy ra lỗi hệ thống."),
            };

            if (status == 500) logger.LogError(ex, "Unhandled exception");

            var problem = new ProblemDetails { Status = status, Title = title, Detail = detail };
            problem.Extensions["traceId"] = ctx.TraceIdentifier;

            ctx.Response.StatusCode = status;
            await ctx.Response.WriteAsJsonAsync(problem, (System.Text.Json.JsonSerializerOptions?)null, "application/problem+json");
        }
    }
}
