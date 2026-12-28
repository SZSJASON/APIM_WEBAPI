
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Scalar.AspNetCore;
using System.Text;

namespace APIM_WEBAPI
{
    public class Program
    {
        public static void Main(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);

            //將系統設定檔交給全域小幫手（這會自動包含 appsettings.json 與 Docker 環境變數）
            AppConfigHelper.Initialize(builder.Configuration);

            // ==========================================
            // 1. 註冊服務區 (對應舊版的 ConfigureServices)
            // ==========================================

            // 設定 CORS (允許 Angular 帶 Cookie)
            builder.Services.AddCors(options =>
            {
                options.AddPolicy("AllowAngular", policy =>
                {
                    policy.WithOrigins(
                            "http://10.1.1.84", "http://localhost:4200", "http://localhost:80",
                            "https://localhost:4200", "https://localhost:80", "https://localhost:44348",
                            "https://localhost:1234", "http://localhost:1234")
                          .AllowAnyHeader()
                          .AllowAnyMethod()
                          .AllowCredentials(); // 允許帶 Cookie
                });
            });

            //註冊 Controller 並啟用 NewtonsoftJson (支援 DataTable 序列化)
            builder.Services.AddControllers().AddNewtonsoftJson();

            // Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
            // 註冊 OpenAPI (取代舊版的 AddSwaggerGen)
            builder.Services.AddOpenApi();

            // 設定 JWT 驗證 (從 HttpOnly Cookie 讀取 Token)
            builder.Services.AddAuthentication(options =>
            {
                options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
                options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
            })
            .AddJwtBearer(options =>
            {
                // 防止 .NET 10 自動把 ClaimTypes 轉成舊式 XML URI
                options.MapInboundClaims = false;

                options.Events = new JwtBearerEvents
                {
                    OnMessageReceived = context =>
                    {
                        // 從 Cookie 讀取 Token
                        context.Token = context.Request.Cookies["AuthToken"];
                        return Task.CompletedTask;
                    }
                };

                // 設定驗證規則 (建議未來將金鑰移至 appsettings.json 讀取)
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidateAudience = true,
                    ValidateLifetime = true,
                    ValidateIssuerSigningKey = true,
                    ValidIssuer = "APIMWEB",
                    ValidAudience = "APIM_WEBAPI",
                    ClockSkew = TimeSpan.Zero, // 與驗證邏輯一致，不允許時間誤差
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes("APIMWEB_KEYAPIMWEB_KEYAPIMWEB_KEYAPIMWEB_KEYAPIMWEB_KEYAPIMWEB_KEYAPIMWEB_KEYAPIMWEB_KEYAPIMWEB_KEYAPIMWEB_KEYAPIMWEB_KEYAPIMWEB_KEYAPIMWEB_KEYAPIMWEB_KEY"))
                };
            });

            var app = builder.Build();

            // Configure the HTTP request pipeline.
            // ==========================================
            // 2. 設定請求管線區 (對應舊版的 Configure)
            // 注意：以下順序非常重要，請勿隨意調動！
            //2026/12/16改成不區分環境都能看到scalar視覺化測試頁面，方便測試人員使用
            // ==========================================
            //if (app.Environment.IsDevelopment())
            //{

            //}
            app.MapOpenApi();            // 這是原本勾選 OpenAPI 產生的
            app.MapScalarApiReference(); // 2. 加上這行，啟用視覺化 API 測試網頁

            app.UseHttpsRedirection();

            // 注意：現代 .NET 已自動整合 UseRouting 與 UseEndpoints，不需手動寫出來
            app.UseCors("AllowAngular"); // 必須放在 UseAuthentication 之前

            app.UseAuthentication();     // 1. 先驗證身份 (你是誰)
            app.UseAuthorization();      // 2. 再驗證權限 (你能做什麼)

            app.MapControllers();        // 對應舊版的 UseEndpoints

            app.Run();
        }
    }
}
