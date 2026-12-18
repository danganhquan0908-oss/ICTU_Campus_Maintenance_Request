namespace CampusMaintenance.Application.DTOs.Common;

public class ApiResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public object? Details { get; set; }

    public static ApiResponse Ok(string message = "") => new() { Success = true, Message = message };
    public static ApiResponse Fail(string message, object? details = null) => new() { Success = false, Message = message, Details = details };
}

public class ApiResponse<T> : ApiResponse
{
    public T? Data { get; set; }

    public static ApiResponse<T> Ok(T data, string message = "") => new() { Success = true, Message = message, Data = data };
    public new static ApiResponse<T> Fail(string message, object? details = null) => new() { Success = false, Message = message, Details = details };
}
