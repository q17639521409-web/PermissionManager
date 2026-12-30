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

    private async Task<string> LoginAsAdminAsync()
    {
        var response = await _client.PostAsJsonAsync("/api/auth/login",
            new { username = "admin", password = "123456" });
        var root = await ReadJsonAsync(response);
        return root.GetProperty("data").GetProperty("token").GetString();
    }

    private async Task<JsonElement> GetAuthorizedJsonAsync(string url, string token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
        var response = await _client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ReadJsonAsync(response);
    }

    [Fact]
    public async Task Login_Then_UserInfo_And_Menus_ReturnTypedData()
    {
        var token = await LoginAsAdminAsync();

        var userInfo = await GetAuthorizedJsonAsync("/api/auth/userinfo", token);
        Assert.Equal("100000", userInfo.GetProperty("resultCode").GetString());
        var infoData = userInfo.GetProperty("data");
        Assert.Equal("admin", infoData.GetProperty("username").GetString());
        Assert.Equal(JsonValueKind.Number, infoData.GetProperty("id").ValueKind);
        Assert.Contains(infoData.GetProperty("roles").EnumerateArray(), r => r.GetString() == "admin");

        var menus = await GetAuthorizedJsonAsync("/api/auth/menus", token);
        Assert.Equal("100000", menus.GetProperty("resultCode").GetString());
        Assert.Equal(JsonValueKind.Array, menus.GetProperty("data").ValueKind);
        Assert.True(menus.GetProperty("data").GetArrayLength() > 0);
    }

    [Fact]
    public async Task UserList_ReturnsPagedShape()
    {
        var token = await LoginAsAdminAsync();

        var root = await GetAuthorizedJsonAsync("/api/system/user/list?page=1&size=10", token);
        Assert.Equal("100000", root.GetProperty("resultCode").GetString());
        var data = root.GetProperty("data");
        Assert.Equal(JsonValueKind.Array, data.GetProperty("list").ValueKind);
        Assert.Equal(JsonValueKind.Number, data.GetProperty("total").ValueKind);
        Assert.True(data.GetProperty("total").GetInt32() >= 1);
    }
}