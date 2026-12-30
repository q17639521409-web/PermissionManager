using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace PermissionManagerWebAPI.Tests;

/// <summary>
/// 统一响应外壳（CoreFrame ResultModel）集成测试：登录成功 100000、密码错误 10001、无 token 401。
/// 走真实 HTTP 管线与 sql/permissionmanager.db（与 SqliteDatabaseTests 同一个库，需先执行 Initialize）。
/// 运行：dotnet test --filter "FullyQualifiedName~ResponseEnvelopeTests"
/// </summary>
public class ResponseEnvelopeTests : IClassFixture<ResponseEnvelopeTests.Factory>
{
    public class Factory : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Production"); // 跳过 Swagger XML 文档依赖，只验证接口管线
        }
    }

    private readonly HttpClient _client;

    public ResponseEnvelopeTests(Factory factory)
    {
        _client = factory.CreateClient();
    }

    private static async Task<JsonElement> ReadJsonAsync(HttpResponseMessage response)
    {
        var text = await response.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(text);
        return doc.RootElement.Clone();
    }

    [Fact]
    public async Task Login_Success_ReturnsResultCode100000WithToken()
    {
        var response = await _client.PostAsJsonAsync("/api/auth/login",
            new { username = "admin", password = "123456" });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var root = await ReadJsonAsync(response);
        Assert.Equal("100000", root.GetProperty("resultCode").GetString());
        Assert.False(string.IsNullOrWhiteSpace(root.GetProperty("data").GetProperty("token").GetString()));
    }

    [Fact]
    public async Task Login_WrongPassword_ReturnsResultCode10001()
    {
        var response = await _client.PostAsJsonAsync("/api/auth/login",
            new { username = "admin", password = "wrong-password" });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var root = await ReadJsonAsync(response);
        Assert.Equal("10001", root.GetProperty("resultCode").GetString());
        Assert.Equal("用户名或密码错误", root.GetProperty("resultMsg").GetString());
    }

    [Fact]
    public async Task ProtectedApi_WithoutToken_ReturnsHttp401WithResultModelBody()
    {
        var response = await _client.GetAsync("/api/auth/menus");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);

        var root = await ReadJsonAsync(response);
        Assert.Equal("401", root.GetProperty("resultCode").GetString());
        Assert.Equal("登录已过期，请重新登录", root.GetProperty("resultMsg").GetString());
    }
}