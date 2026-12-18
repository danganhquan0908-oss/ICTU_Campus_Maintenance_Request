using System.Diagnostics;
using CampusMaintenance.Application.DTOs.Common;
using CampusMaintenance.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace CampusMaintenance.Api.Middlewares;

public sealed class GlobalExceptionHandlerMiddleware(RequestDelegate next, ILogger<GlobalExceptionHandlerMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
        {
            if (!context.Response.HasStarted)
                context.Response.StatusCode = StatusCodes.Status499ClientClosedRequest;
        }
        catch (Exception ex)
        {
            await HandleExceptionAsync(context, ex);
        }
    }

    private async Task HandleExceptionAsync(HttpContext context, Exception exception)
    {
        var traceId = Activity.Current?.Id ?? context.TraceIdentifier;
        int statusCode;
        ApiResponse payload;

        switch (exception)
        {
            case EmergencyGuardrailException emergencyEx:
                statusCode = StatusCodes.Status422UnprocessableEntity;
                payload = ApiResponse.Fail(emergencyEx.Message, new
                {
                    IsPotentialEmergency = true,
                    emergencyEx.MatchedKeywords,
                    emergencyEx.EmergencyHotline
                });
                logger.LogWarning("Emergency guardrail triggered (TraceId: {TraceId}): {Keywords}", traceId, string.Join(", ", emergencyEx.MatchedKeywords));
                break;

            case CampusMaintenanceDomainException domainEx:
                statusCode = StatusCodes.Status400BadRequest;
                payload = ApiResponse.Fail(domainEx.Message);
                logger.LogWarning("Domain rule violation (TraceId: {TraceId}): {Message}", traceId, domainEx.Message);
                break;

            case ConcurrencyConflictException concurrencyEx:
                statusCode = StatusCodes.Status409Conflict;
                payload = ApiResponse.Fail(concurrencyEx.Message);
                logger.LogWarning("Optimistic concurrency conflict (TraceId: {TraceId}).", traceId);
                break;

            case DbUpdateConcurrencyException:
                statusCode = StatusCodes.Status409Conflict;
                payload = ApiResponse.Fail("Phiếu vừa được người dùng khác cập nhật. Vui lòng tải lại dữ liệu mới nhất.");
                logger.LogWarning("EF Core concurrency conflict (TraceId: {TraceId}).", traceId);
                break;

            case UnauthorizedAccessException unauthEx:
                statusCode = StatusCodes.Status403Forbidden;
                payload = ApiResponse.Fail(unauthEx.Message);
                logger.LogWarning("Forbidden access (TraceId: {TraceId}): {Message}", traceId, unauthEx.Message);
                break;

            case KeyNotFoundException notFoundEx:
                statusCode = StatusCodes.Status404NotFound;
                payload = ApiResponse.Fail(notFoundEx.Message);
                break;

            default:
                statusCode = StatusCodes.Status500InternalServerError;
                payload = ApiResponse.Fail("Đã xảy ra lỗi hệ thống. Vui lòng thử lại sau.", new { TraceId = traceId });
                logger.LogError(exception, "Unhandled server error (TraceId: {TraceId}) on {Method} {Path}", traceId, context.Request.Method, context.Request.Path);
                break;
        }

        if (context.Response.HasStarted) return;
        context.Response.StatusCode = statusCode;
        await context.Response.WriteAsJsonAsync(payload, context.RequestAborted);
    }
}
