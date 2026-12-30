using Autofac;
using Autofac.Extensions.DependencyInjection;
using CoreFrameWebAPI.Abstractions;
using CoreFrameWebAPI.AspNetCore;
using CoreFrameWebAPI.Core;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using PermissionManagerWebAPI.Application.Auth;
using PermissionManagerWebAPI.Application.Common;
using PermissionManagerWebAPI.WebApi.Security;

var builder = WebApplication.CreateBuilder(args);

// ① 配置必须最先注入：框架内 AppSetting.App 读的是静态 Configuration，晚于任何 AddFrame* 会读到空值
builder.Services.AddSingleton(new AppSetting(builder.Configuration));

builder.Services.AddEndpointsApiExplorer();
builder.AddFrameJwt();                       // ② 接收者是 WebApplicationBuilder，不是 IServiceCollection
builder.Services.AddFrameAuthorization();
builder.Services.AddFrameSwagger();
builder.Services.AddFrameSqlSugar();
builder.Services.AddHttpContextAccessor();
builder.Services.AddMemoryCache();           // 登出黑名单
builder.Services.AddControllers();
builder.Services.AddFrameEventBus(builder.Configuration);
builder.Services.AddFrameHttpClients(builder.Configuration);
builder.Services.AddSingleton<ITokenService, TokenService>();   // WebApi 程序集，需手动注册

// 补 JWT 行为：claim 不做默认重命名（保持 uid / jti / role 原始名）+ 401 响应体按契约外壳
builder.Services.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options =>
{
    options.MapInboundClaims = false;
    options.TokenValidationParameters.NameClaimType = "unique_name";
    options.TokenValidationParameters.RoleClaimType = "role";
    options.Events.OnChallenge = async context =>
    {
        context.HandleResponse();
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        // 401 响应体同样使用 ResultModel 外壳（resultCode=401）
        await context.Response.WriteAsJsonAsync(ResultHelper.Unauthorized());
    };
    // 覆盖框架默认失败回调：它会对畸形 token 二次解析并抛异常，导致 500 而不是 401
    options.Events.OnAuthenticationFailed = context =>
    {
        context.NoResult();
        return Task.CompletedTask;
    };
});

// ③ 业务程序集必须显式传给 Autofac：服务靠这里的扫描按 AsImplementedInterfaces 注册
builder.Host.UseServiceProviderFactory(new AutofacServiceProviderFactory());
builder.Host.ConfigureContainer<ContainerBuilder>(container =>
    container.RegisterModule(new AutofacModuleRegister(typeof(AuthAppService).Assembly)));

var app = builder.Build();

app.UseRouting();
app.UseStaticHttpContexts();                 // SQL 审计日志需要取到 IP/API/User
if (app.Environment.IsDevelopment())
{
    app.UseFrameSwagger();
}

app.UseAuthentication();
app.UseMiddleware<TokenBlacklistMiddleware>();   // 必须在 UseAuthentication 之后
app.UseAuthorization();
app.MapControllers();
app.Run();

/// <summary>供集成测试 WebApplicationFactory&lt;Program&gt; 引用（顶层语句生成的 Program 默认是 internal）。</summary>
public partial class Program;