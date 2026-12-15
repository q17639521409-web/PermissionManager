namespace PermissionManagerWebAPI.Application.Common;

/// <summary>
/// 分页响应体，契约要求 data = { list, total }（序列化后为 camelCase）。
/// </summary>
public class PagedResult<T>
{
    public List<T> List { get; set; } = new();
    public int Total { get; set; }
}