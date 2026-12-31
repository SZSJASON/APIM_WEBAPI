using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ApplicationModels;
using Microsoft.IdentityModel.Tokens;
using Newtonsoft.Json;
using APIM_WEBAPI.Models;
using static APIM_WEBAPI.Models.COMMONModel;
using System.Data;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;

namespace APIM_WEBAPI.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class COMMONController : ControllerBase
    {
        #region 全域變數與建構子
        // 取得此 Controller 對應的 Model
        private readonly COMMONModel Gv_cqModel = new COMMONModel();

        // 定義常數，方便管理不同的 Token 適用對象與類型，用來區分「Angular 管理後台」與「AI Agent」的門票
        private const string AUDIENCE_ADMIN = "APIM_ADMIN_PORTAL"; // 專供 Angular 管理後台使用
        private const string AUDIENCE_AGENT = "MCP_GATEWAY";       // 專供 AI Agent / MCP Server 查詢使用
        private const string TYPE_ACCESS = "access";               // 短效期存取權杖
        private const string TYPE_REFRESH = "refresh";             // 長效期換票權杖

        // 定義業界標準的角色 (Role) 與權限範圍 (Scope) 常數
        private const string ROLE_ADMIN = "Admin";                 // 系統管理員角色
        private const string ROLE_USER = "Operator";               // 一般查詢/作業人員角色（通用命名，適用於品保、工程、製造等單位）
        private const string SCOPE_ADMIN = "ADMIN:ALL";            // 後台完整管理權限範圍
        private const string SCOPE_HISTORY = "HISTORY:READ";       // 產品生產履歷查詢權限範圍

        // JWT 的金鑰
        private const string Gv_SEC_KEY = "APIMWEB_KEYAPIMWEB_KEYAPIMWEB_KEYAPIMWEB_KEYAPIMWEB_KEYAPIMWEB_KEYAPIMWEB_KEYAPIMWEB_KEYAPIMWEB_KEYAPIMWEB_KEYAPIMWEB_KEYAPIMWEB_KEYAPIMWEB_KEY";

        // Cookie 安全性設定
        private readonly bool Gv_Secure;
        private readonly SameSiteMode Gv_SameSite;

        public COMMONController(IWebHostEnvironment env)
        {
            if (env.IsDevelopment())
            {
                // 本機開發環境 (HTTPS 跨網域需要 Secure=true + SameSite=None)
                Gv_Secure = true;
                Gv_SameSite = SameSiteMode.None;
            }
            else
            {
                // 測試區或正式區
                // 不管發佈時選擇Debug或Release，都會使用這組
                Gv_Secure = false;
                Gv_SameSite = SameSiteMode.Lax;
            }
        }
        #endregion

        #region JWT相關
        /// <summary>
        /// 【測試用 - 驗證 JWT】
        /// </summary>
        [HttpGet("[action]")]
        [Authorize] // 這行表示需要 JWT 驗證
        public IActionResult SecureEndpoint()
        {
            // 【新增防呆】避免有人拿長效期的 Refresh Token 冒充 Access Token 呼叫業務 API
            if (User.FindFirst("token_type")?.Value != TYPE_ACCESS)
            {
                return Unauthorized(new { message = "Token 類型錯誤，禁止使用 Refresh Token 呼叫業務 API！" });
            }

            // 因為 Program.cs 設了 MapInboundClaims = false，這裡直接抓 ClaimTypes.Name 即可
            var Lv_userName = User.FindFirst(ClaimTypes.Name)?.Value ?? User.Identity?.Name;
            var Lv_role = User.FindFirst(ClaimTypes.Role)?.Value;
            var Lv_scope = User.FindFirst("scope")?.Value;

            return Ok(new { message = "JWT 驗證成功！", user = Lv_userName, role = Lv_role, scope = Lv_scope });
        }

        /// <summary>
        /// 【取得登入資訊並發放 Token】
        /// </summary>
        /// <param name="param">前端傳入的帳號密碼參數物件</param>
        /// <returns>登入結果與人員資訊（或 Agent 專用 Token JSON）</returns>
        [HttpPost("[action]")]
        public IActionResult API_GET_LOGIN_INFO([FromBody] input_Param param)
        {
            try
            {
                //說明：Angular 管理後台與 AI Agent 共用此支登入驗證。
                //- 後台呼叫：POST /api/COMMON/API_GET_LOGIN_INFO（Token 寫入 HttpOnly Cookie）
                //- Agent 呼叫：POST /api/COMMON/API_GET_LOGIN_INFO?source=agent（Token 以 JSON 回傳出去）

                //-----------------------------------------------------------------------------------------------------------

                // 檢查前端是否有傳入參數及帳號密碼（格式/欄位缺漏屬於 400 Bad Request）
                if (param == null || string.IsNullOrWhiteSpace(param.EMPNO) || string.IsNullOrWhiteSpace(param.PWD))
                {
                    return BadRequest(new { IsValid = false, Message = "請輸入員工工號與密碼！" });
                }

                // 1. 執行 Model 方法，驗證帳號密碼、檢查是否在職，並回傳人員基本資料
                DataTable Lv_Result = Gv_cqModel.Pbc_GET_LOGIN_INFO(param);

                // 防呆：若查無資料（帳號密碼錯誤、已離職或無權限），直接拒絕並回傳 401，絕不核發 Token
                if (Lv_Result == null || Lv_Result.Rows.Count == 0)
                {
                    return Unauthorized(new { IsValid = false, Message = "帳號密碼錯誤，或無使用權限！" });
                }

                //先取得人員基本資料
                string Lv_json = JsonConvert.SerializeObject(Lv_Result);
                string Lv_empNo = Lv_Result.Rows[0]["EMPNO"]?.ToString() ?? "";
                string Lv_empName = Lv_Result.Rows[0]["NAME"]?.ToString() ?? "";
                string Lv_isAdmin = Lv_Result.Rows[0]["IS_ADMIN"]?.ToString() ?? "N"; // 取得是否為有效管理員

                // 2. 判斷登入來源為「AI Agent 查詢」或「Angular 後台管理」（預設為後台）
                //    這邊同時支援從 JSON Body (param.SOURCE) 或 網址參數 (?SOURCE=agent) 判斷來源，優先判斷Body請求主體
                string Lv_source = !string.IsNullOrEmpty(param.SOURCE) ? param.SOURCE : Request.Query["SOURCE"].ToString();
                bool Lv_isAgent = Lv_source.Equals("agent", StringComparison.OrdinalIgnoreCase);

                // 如果不是 Agent 請求（代表要進 Angular 後台），但該員工不在啟用中的管理員名單內，直接拒絕（權限不足回傳 403 Forbidden）
                if (!Lv_isAgent && Lv_isAdmin != "Y")
                {
                    return StatusCode(403, new { IsValid = false, Message = "您沒有 APIM 管理後台的使用權限！" });
                }

                // 依據來源分配對應的 Role（角色）與 Scope（權限範圍）
                string Lv_targetAudience = Lv_isAgent ? AUDIENCE_AGENT : AUDIENCE_ADMIN;
                string Lv_targetRole = Lv_isAgent ? ROLE_USER : ROLE_ADMIN;
                string Lv_targetScope = Lv_isAgent ? SCOPE_HISTORY : SCOPE_ADMIN;

                // 3. 設定有效期限（Agent 給 1 小時 / 7 天免重複登入；後台維持 20 分鐘 / 1 天）
                //    也就是說使用者使用Agent的當下，登入的門票只能使用1小時，過了1小時會自動換新，但換新的機制只維持7天，7天到期就必須重新登入一次
                var Lv_accessExpire = Lv_isAgent ? DateTime.UtcNow.AddHours(1) : DateTime.UtcNow.AddMinutes(20);
                var Lv_refreshExpire = Lv_isAgent ? DateTime.UtcNow.AddDays(7) : DateTime.UtcNow.AddDays(1);

                // 4. 簽發 Access Token 與 Refresh Token（寫入對應的 Audience、Role 與 Scope 防止跨系統越權）
                string Lv_jwt = GenerateJwtToken(Lv_empNo, Lv_empName, Lv_targetAudience, Lv_targetRole, Lv_targetScope, TYPE_ACCESS, Lv_accessExpire);
                string Lv_jwtRefresh = GenerateJwtToken(Lv_empNo, Lv_empName, Lv_targetAudience, Lv_targetRole, Lv_targetScope, TYPE_REFRESH, Lv_refreshExpire);

                // 5. 依據來源決定憑證Token交付方式
                if (Lv_isAgent)
                {
                    // AI Agent 模式：回傳符合 OAuth 2.0 規範的 JSON 供 Agent 伺服器保存
                    return Ok(new
                    {
                        IsValid = true,
                        access_token = Lv_jwt,
                        refresh_token = Lv_jwtRefresh,
                        token_type = "Bearer",
                        expires_in = 3600,
                        scope = Lv_targetScope // 符合 OAuth 2.0 標準，回傳授權的 scope 給 Agent 參考
                    });
                }
                else
                {
                    // Angular 後台模式：寫入 HttpOnly Cookie，且不在 JSON 中回傳明文 Token 避免 XSS 竊取
                    SetAuthCookie("AuthToken", Lv_jwt, Lv_accessExpire);
                    SetAuthCookie("RefreshToken", Lv_jwtRefresh, Lv_refreshExpire);

                    return Ok(new
                    {
                        IsValid = true,
                        UserInfo = Lv_json
                    });
                }
            }
            catch (Exception ex)
            {
                // 驗證帳密或權限失敗會丟出 Exception，回傳 401 Unauthorized 符合驗證失敗的 HTTP 語意
                return Unauthorized(new { IsValid = false, Message = ex.Message });
            }
        }

        /// <summary>
        /// 【短效期 TOKEN 交接】
        /// </summary>
        /// <returns>交接結果狀態</returns>
        [HttpGet("[action]")]
        public IActionResult API_EXCHANGE_TOKEN()
        {
            try
            {
                //說明：供 Angular 後台進行初始交接憑證換發正式 Access Token

                //-----------------------------------------------------------------------------------------------------------

                // 從 Cookie 取出短效期 Token，驗證是否存在
                var Lv_shortToken = Request.Cookies["AuthToken"];
                if (string.IsNullOrEmpty(Lv_shortToken))
                {
                    return Unauthorized(new { IsValid = false, Message = "交接憑證不存在，請重新登入！" });
                }

                // 驗證後台短效期 Token（嚴格限定必須為 AUDIENCE_ADMIN 且為 access 類型）
                var Lv_principal = ValidateJwtToken(Lv_shortToken, AUDIENCE_ADMIN, TYPE_ACCESS);
                string Lv_empNo = Lv_principal.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "";
                string Lv_empName = Lv_principal.FindFirst(ClaimTypes.Name)?.Value ?? "";

                // 延續原本 Token 內的 Role 與 Scope
                string Lv_role = Lv_principal.FindFirst(ClaimTypes.Role)?.Value ?? ROLE_ADMIN;
                string Lv_scope = Lv_principal.FindFirst("scope")?.Value ?? SCOPE_ADMIN;

                // 驗證成功 → 簽發新的正式後台 Token
                var Lv_newExpire = DateTime.UtcNow.AddMinutes(20);
                var Lv_jwt = GenerateJwtToken(Lv_empNo, Lv_empName, AUDIENCE_ADMIN, Lv_role, Lv_scope, TYPE_ACCESS, Lv_newExpire);

                // 存入 HttpOnly Cookie
                SetAuthCookie("AuthToken", Lv_jwt, Lv_newExpire);

                return Ok(new { IsValid = true, Message = "交接成功，已產生正式 Token" });
            }
            catch (Exception ex)
            {
                return Unauthorized(new { IsValid = false, Message = "交接失敗：" + ex.Message });
            }
        }

        /// <summary>
        /// 【驗證 TOKEN（Angular 後台專用）】
        /// </summary>
        /// <returns>驗證狀態與解析出的員工 Claims 資訊</returns>
        [HttpGet("[action]")]
        public IActionResult API_VALIDATE_TOKEN()
        {
            try
            {
                //說明：讀取瀏覽器 HttpOnly Cookie 中的 AuthToken，確認後台管理員登入狀態是否有效

                //-----------------------------------------------------------------------------------------------------------

                // 從 Cookie 取出 Access Token
                var Lv_token = Request.Cookies["AuthToken"];
                if (string.IsNullOrEmpty(Lv_token))
                {
                    return Unauthorized(new { IsValid = false, Message = "登入憑證不存在或已過期，請重新登入！" });
                }

                // 嚴格限定只有 AUDIENCE_ADMIN（後台管理員門票）才能通過驗證，Agent 門票會直接被擋下
                var Lv_principal = ValidateJwtToken(Lv_token, AUDIENCE_ADMIN, TYPE_ACCESS);

                return Ok(new
                {
                    IsValid = true,
                    Claims = Lv_principal.Claims.Select(c => new { c.Type, c.Value })
                });
            }
            catch (Exception ex)
            {
                string Lv_sMSG = ex.Message switch
                {
                    var m when m.Contains("IDX10223") => "(IDX10223)登入憑證已過期，請重新登入！",
                    var m when m.Contains("IDX10517") => "登入資料有誤，請重新登入！",
                    _ => ex.Message
                };

                return Unauthorized(new { IsValid = false, Message = Lv_sMSG });
            }
        }

        /// <summary>
        /// 【HttpGet 刷新 TOKEN（Angular 後台專用 - GET Cookie 模式）】
        /// </summary>
        /// <returns>刷新結果狀態</returns>
        [HttpGet("[action]")]
        public IActionResult API_REFRESH_TOKEN()
        {
            try
            {
                //說明：當後台 Access Token 過期時，前端自動呼叫此支 API，利用 Cookie 中的 RefreshToken 換發新票

                //-----------------------------------------------------------------------------------------------------------

                // 從 Cookie 取出 Refresh Token
                var Lv_refreshToken = Request.Cookies["RefreshToken"];
                if (string.IsNullOrEmpty(Lv_refreshToken))
                {
                    return Unauthorized(new { IsValid = false, Message = "Refresh Token 不存在，請重新登入！" });
                }

                // 驗證簽章、對象(AUDIENCE_ADMIN) 以及必須是 refresh 類型
                var Lv_principal = ValidateJwtToken(Lv_refreshToken, AUDIENCE_ADMIN, TYPE_REFRESH);
                string Lv_empNo = Lv_principal.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "";
                string Lv_empName = Lv_principal.FindFirst(ClaimTypes.Name)?.Value ?? "";

                // 換發新票前，確認該員工仍在職（LEV_DATE IS NULL）
                if (!Gv_cqModel.Pbc_IS_EMPLOYEE_ACTIVE(Lv_empNo))
                {
                    return Unauthorized(new { IsValid = false, Message = "人員已離職或停權，請重新登入！" });
                }

                // 從 Refresh Token 繼承原本的 Role 與 Scope
                string Lv_role = Lv_principal.FindFirst(ClaimTypes.Role)?.Value ?? ROLE_ADMIN;
                string Lv_scope = Lv_principal.FindFirst("scope")?.Value ?? SCOPE_ADMIN;

                // 簽發新的後台 Access Token 並寫回 HttpOnly Cookie
                var Lv_newExpire = DateTime.UtcNow.AddMinutes(20);
                var Lv_newJwt = GenerateJwtToken(Lv_empNo, Lv_empName, AUDIENCE_ADMIN, Lv_role, Lv_scope, TYPE_ACCESS, Lv_newExpire);
                SetAuthCookie("AuthToken", Lv_newJwt, Lv_newExpire);

                return Ok(new { IsValid = true, Message = "Access Token 已刷新" });
            }
            catch
            {
                return Unauthorized(new { IsValid = false, Message = "Refresh Token 已過期或無效，請重新登入！" });
            }
        }

        /// <summary>
        /// 【HttpPost 刷新 TOKEN（AI Agent 專用 - POST Body 模式）】
        /// </summary>
        /// <param name="request">包含 refresh_token 的請求物件</param>
        /// <returns>新的 Access Token JSON</returns>
        [HttpPost("[action]")]
        public IActionResult API_AGENT_REFRESH_TOKEN([FromBody] RefreshTokenRequest request)
        {
            try
            {
                //說明：當員工在 Agent 的 1 小時門票過期時，Agent 會在背景自動呼叫此支 API 換取新門票，員工無需重新登入

                //-----------------------------------------------------------------------------------------------------------

                if (request == null || string.IsNullOrEmpty(request.RefreshToken))
                {
                    return Unauthorized(new { error = "invalid_request", error_description = "缺少 Refresh Token" });
                }

                // 驗證簽章、對象(AUDIENCE_AGENT) 以及必須是 refresh 類型
                var Lv_principal = ValidateJwtToken(request.RefreshToken, AUDIENCE_AGENT, TYPE_REFRESH);
                string Lv_empNo = Lv_principal.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "";
                string Lv_empName = Lv_principal.FindFirst(ClaimTypes.Name)?.Value ?? "";

                // 換發新票前，確認該員工仍在職（LEV_DATE IS NULL），阻斷離職員工繼續透過 7 天期 Refresh Token 換票
                if (!Gv_cqModel.Pbc_IS_EMPLOYEE_ACTIVE(Lv_empNo))
                {
                    return Unauthorized(new { error = "invalid_grant", error_description = "員工已離職或停權，請重新登入！" });
                }

                // 從 Refresh Token 繼承原本的 Role 與 Scope
                string Lv_role = Lv_principal.FindFirst(ClaimTypes.Role)?.Value ?? ROLE_USER;
                string Lv_scope = Lv_principal.FindFirst("scope")?.Value ?? SCOPE_HISTORY;

                // 簽發新的 1 小時 Agent Access Token
                var Lv_newExpire = DateTime.UtcNow.AddHours(1);
                var Lv_newJwt = GenerateJwtToken(Lv_empNo, Lv_empName, AUDIENCE_AGENT, Lv_role, Lv_scope, TYPE_ACCESS, Lv_newExpire);

                return Ok(new
                {
                    access_token = Lv_newJwt,
                    token_type = "Bearer",
                    expires_in = 3600,
                    scope = Lv_scope // 符合 OAuth 2.0 規範回傳 scope
                });
            }
            catch
            {
                return Unauthorized(new { error = "invalid_grant", error_description = "Refresh Token 已過期或無效，請重新登入！" });
            }
        }

        /// <summary>
        /// 【清除 TOKEN（登出）】
        /// </summary>
        /// <returns>登出結果狀態</returns>
        [HttpGet("[action]")]
        public IActionResult API_REMOVE_TOKEN()
        {
            try
            {
                //說明：將瀏覽器中的 AuthToken 與 RefreshToken Cookie 設為過期以完成登出
                //-----------------------------------------------------------------------------------------------------------
                var Lv_expiredDate = DateTime.UtcNow.AddDays(-1);
                SetAuthCookie("AuthToken", "", Lv_expiredDate);
                SetAuthCookie("RefreshToken", "", Lv_expiredDate);
                return Ok(new { IsValid = true, Message = "已成功登出，Token 已清除。" });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { IsValid = false, Message = "登出失敗：" + ex.Message });
            }
        }

        /// <summary>
        /// 【核心共用引擎：產生 JWT Token】
        /// </summary>
        /// <param name="empNo">員工工號</param>
        /// <param name="empName">員工姓名</param>
        /// <param name="audience">適用對象（APIM_ADMIN_PORTAL 或 MCP_GATEWAY）</param>
        /// <param name="tokenType">權杖類型（access 或 refresh）</param>
        /// <param name="expires">過期時間（UTC）</param>
        /// <returns>簽章後的 JWT 字串</returns>
        [NonAction]
        private string GenerateJwtToken(string empNo, string empName, string audience, string role, string scope, string tokenType, DateTime expires)
        {
            //說明：統一封裝人員工號、姓名、角色(Role)、權限範圍(Scope)、適用系統(Audience)與權杖類型(access/refresh)，並使用 HmacSha256 簽章
            //-----------------------------------------------------------------------------------------------------------
            var Lv_claims = new[]
            {
                new Claim(ClaimTypes.NameIdentifier, empNo),
                new Claim(ClaimTypes.Name, empName),
                new Claim(ClaimTypes.Role, role),      // 標記角色身分
                new Claim("scope", scope),             // 標記權限範圍
                new Claim("token_type", tokenType)     // 標記此 Token 為 access 或 refresh，防止混用
            };
            var Lv_key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(Gv_SEC_KEY));
            var Lv_creds = new SigningCredentials(Lv_key, SecurityAlgorithms.HmacSha256);
            var Lv_token = new JwtSecurityToken(
                issuer: "APIMWEB",
                audience: audience, // 寫入適用對象，確保後台與 Agent 門票嚴格隔離
                claims: Lv_claims,
                expires: expires,
                signingCredentials: Lv_creds
            );
            return new JwtSecurityTokenHandler().WriteToken(Lv_token);
        }

        /// <summary>
        /// 【核心共用引擎：驗證 JWT Token】
        /// </summary>
        /// <param name="token">待驗證的 JWT 字串</param>
        /// <param name="expectedAudience">預期的適用對象（APIM_ADMIN_PORTAL 或 MCP_GATEWAY）</param>
        /// <param name="expectedTokenType">預期的權杖類型（預設為 access）</param>
        /// <returns>驗證通過後的 ClaimsPrincipal 身分物件</returns>
        [NonAction]
        public ClaimsPrincipal ValidateJwtToken(string token, string expectedAudience, string expectedTokenType = TYPE_ACCESS)
        {
            //說明：驗證 Token 的簽發者、適用對象、有效期限、數位簽章及權杖類型
            //注意：加上 [NonAction] 避免被 ASP.NET Core 誤判為對外開放的 HTTP API 路由

            //-----------------------------------------------------------------------------------------------------------

            var Lv_key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(Gv_SEC_KEY));

            var Lv_tokenHandler = new JwtSecurityTokenHandler
            {
                MapInboundClaims = false // 保持與 Program.cs 一致的 Claim 解析方式
            };

            var Lv_validationParameters = new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidIssuer = "APIMWEB",
                ValidateAudience = true,
                ValidAudience = expectedAudience, // 嚴格比對用途！品保 Token 拿到後台驗證會直接拋出例外擋掉
                ValidateLifetime = true,
                IssuerSigningKey = Lv_key,
                ValidateIssuerSigningKey = true,
                ClockSkew = TimeSpan.Zero
            };

            var Lv_principal = Lv_tokenHandler.ValidateToken(token, Lv_validationParameters, out _);

            // 額外防呆：防止拿長效期的 Refresh Token 冒充 Access Token 呼叫業務 API
            var Lv_typeClaim = Lv_principal.FindFirst("token_type")?.Value;
            if (Lv_typeClaim != expectedTokenType)
            {
                throw new SecurityTokenException("Token 類型錯誤，禁止越權使用！");
            }
            return Lv_principal;
        }

        /// <summary>
        /// 【設定 HttpOnly Cookie】
        /// 說明：將 Token 寫入瀏覽器 Cookie，並啟用 HttpOnly 防止前端 JavaScript 讀取。
        /// </summary>
        /// <param name="cookieName">Cookie 名稱</param>
        /// <param name="tokenValue">Token 值</param>
        /// <param name="expires">過期時間（UTC）</param>
        [NonAction]
        private void SetAuthCookie(string cookieName, string tokenValue, DateTime expires)
        {
            Response.Cookies.Append(cookieName, tokenValue, new CookieOptions
            {
                HttpOnly = true,
                Secure = Gv_Secure,
                SameSite = Gv_SameSite,
                Expires = expires
            });
        }

        /// <summary>
        /// 【Agent 刷新 Token 請求參數模型】
        /// </summary>
        public class RefreshTokenRequest
        {
            [JsonProperty("refresh_token")]
            public string? RefreshToken { get; set; }
        }
        #endregion

        #region 後台人員管理
        /// <summary>
        /// 【取得後台人員資訊】
        /// </summary>
        /// <param name="param">查詢條件參數</param>
        /// <returns>後台管理人員清單 JSON</returns>
        [HttpGet("[action]")]
        [Authorize(Policy = "AdminOnly")] //限制只有持有後台管理員門票才能查詢名單
        public IActionResult API_GET_ADMINS_DATA([FromQuery] input_Param param)
        {
            try
            {
                // 禁止使用 Refresh Token 呼叫業務 API
                if (User.FindFirst("token_type")?.Value != TYPE_ACCESS)
                {
                    return Unauthorized(new { message = "Token 類型錯誤，禁止使用 Refresh Token 呼叫 API！" });
                }

                output_Param Lv_Result = Gv_cqModel.Pbc_GET_ADMINS_DATA(param);
                string Lv_json = JsonConvert.SerializeObject(Lv_Result);
                return Ok(Lv_json);
            }
            catch (Exception ex)
            {
                return BadRequest(new { message = ex.Message }); // 回傳 400 BadRequest，包含錯誤訊息
            }
        }

        /// <summary>
        /// 【寫入後台人員資訊】
        /// </summary>
        /// <returns>執行結果 JSON</returns>
        [HttpPost("[action]")]
        [Authorize(Policy = "AdminOnly")] //限制只有持有後台管理員門票才能查詢名單
        public IActionResult API_INSERT_ADMINS_DATA([FromBody] input_Param param)
        {
            try
            {
                // 禁止使用 Refresh Token 呼叫業務 API
                if (User.FindFirst("token_type")?.Value != TYPE_ACCESS)
                {
                    return Unauthorized(new { message = "Token 類型錯誤，禁止使用 Refresh Token 呼叫 API！" });
                }

                string Lv_Result = Gv_cqModel.Pbc_INSERT_ADMINS_DATA(param);
                string Lv_json = JsonConvert.SerializeObject(Lv_Result);
                return Ok(Lv_json);
            }
            catch (Exception ex)
            {
                return BadRequest(new { message = ex.Message }); // 回傳 400 BadRequest，包含錯誤訊息
            }
        }

        /// <summary>
        /// 【修改後台人員資訊】
        /// </summary>
        /// <returns>執行結果 JSON</returns>
        [HttpPost("[action]")]
        [Authorize(Policy = "AdminOnly")] //限制只有持有後台管理員門票才能查詢名單
        public IActionResult API_UPDATE_ADMINS_DATA([FromBody] input_Param param)
        {
            try
            {
                // 禁止使用 Refresh Token 呼叫業務 API
                if (User.FindFirst("token_type")?.Value != TYPE_ACCESS)
                {
                    return Unauthorized(new { message = "Token 類型錯誤，禁止使用 Refresh Token 呼叫 API！" });
                }

                string Lv_Result = Gv_cqModel.Pbc_UPDATE_ADMINS_DATA_INFO(param);
                string Lv_json = JsonConvert.SerializeObject(Lv_Result);
                return Ok(Lv_json);
            }
            catch (Exception ex)
            {
                return BadRequest(new { message = ex.Message }); // 回傳 400 BadRequest，包含錯誤訊息
            }
        }
        #endregion

        #region MCP廠商管理
        /// <summary>
        /// 【取得MCP廠商主檔資料】
        /// </summary>
        /// <param name="param"></param>
        /// <returns></returns>
        [HttpGet]
        [Route("[action]")]
        public IActionResult API_GET_PROVIDERS([FromQuery] input_Param param)
        {
            try
            {
                output_Param Lv_Result = Gv_cqModel.Pbc_GET_PROVIDERS_DATA(param);
                string Lv_json = JsonConvert.SerializeObject(Lv_Result);
                return Ok(Lv_json);
            }
            catch (Exception ex)
            {
                return BadRequest(new { message = ex.Message }); // 回傳 400 BadRequest，包含錯誤訊息
            }
        }

        /// <summary>
        /// 【寫入MCP廠商主檔資料】
        /// </summary>
        [HttpPost("[action]")]
        public IActionResult API_INSERT_PROVIDERS([FromBody] input_Param param)
        {
            try
            {
                string Lv_Result = Gv_cqModel.Pbc_INSERT_PROVIDERS_DATA(param);
                string Lv_json = JsonConvert.SerializeObject(Lv_Result);
                return Ok(Lv_json);
            }
            catch (Exception ex)
            {
                return BadRequest(new { message = ex.Message }); // 回傳 400 BadRequest，包含錯誤訊息
            }
        }

        /// <summary>
        /// 【修改MCP廠商主檔資料】
        /// </summary>
        [HttpPost("[action]")]
        public IActionResult API_UPDATE_PROVIDERS([FromBody] input_Param param)
        {
            try
            {
                string Lv_Result = Gv_cqModel.Pbc_UPDATE_PROVIDERS_DATA(param);
                string Lv_json = JsonConvert.SerializeObject(Lv_Result);
                return Ok(Lv_json);
            }
            catch (Exception ex)
            {
                return BadRequest(new { message = ex.Message }); // 回傳 400 BadRequest，包含錯誤訊息
            }
        }

        //////////////////////////////////////////////////////////////////////////

        /// <summary>
        /// 【取得MCP廠商明細檔金鑰資料】
        /// </summary>
        /// <returns></returns>
        [HttpGet]
        [Route("[action]")]
        public IActionResult API_GET_PROVIDERS_KEYS([FromQuery] input_Param param)
        {
            try
            {
                output_Param Lv_Result = Gv_cqModel.Pbc_GET_PROVIDERS_KEYS_DATA(param);
                string Lv_json = JsonConvert.SerializeObject(Lv_Result);
                return Ok(Lv_json);
            }
            catch (Exception ex)
            {
                return BadRequest(new { message = ex.Message }); // 回傳 400 BadRequest，包含錯誤訊息
            }
        }

        /// <summary>
        /// 【寫入MCP廠商明細檔金鑰資料】
        /// </summary>
        [HttpPost("[action]")]
        public IActionResult API_INSERT_PROVIDERS_KEYS([FromBody] input_Param param)
        {
            try
            {
                string Lv_Result = Gv_cqModel.Pbc_INSERT_PROVIDERS_KEYS_DATA(param);
                string Lv_json = JsonConvert.SerializeObject(Lv_Result);
                return Ok(Lv_json);
            }
            catch (Exception ex)
            {
                return BadRequest(new { message = ex.Message }); // 回傳 400 BadRequest，包含錯誤訊息
            }
        }

        /// <summary>
        /// 【修改MCP廠商明細檔金鑰資料】
        /// </summary>
        [HttpPost("[action]")]
        public IActionResult API_UPDATE_PROVIDERS_KEYS([FromBody] input_Param param)
        {
            try
            {
                string Lv_Result = Gv_cqModel.Pbc_UPDATE_PROVIDERS_KEYS_DATA(param);
                string Lv_json = JsonConvert.SerializeObject(Lv_Result);
                return Ok(Lv_json);
            }
            catch (Exception ex)
            {
                return BadRequest(new { message = ex.Message }); // 回傳 400 BadRequest，包含錯誤訊息
            }
        }
        #endregion

        #region 內部WEBAPI註冊管理、權限管理
        /// <summary>
        /// 【取得內部WEBAPI資料】
        /// </summary>
        /// <returns></returns>
        [HttpGet]
        [Route("[action]")]
        public IActionResult API_GET_WEBAPI([FromQuery] input_Param param)
        {
            try
            {
                output_Param Lv_Result = Gv_cqModel.Pbc_GET_WEBAPI_DATA(param);
                string Lv_json = JsonConvert.SerializeObject(Lv_Result);
                return Ok(Lv_json);
            }
            catch (Exception ex)
            {
                return BadRequest(new { message = ex.Message }); // 回傳 400 BadRequest，包含錯誤訊息
            }
        }

        /// <summary>
        /// 【寫入內部WEBAPI資料】
        /// </summary>
        [HttpPost("[action]")]
        public IActionResult API_INSERT_WEBAPI([FromBody] input_Param param)
        {
            try
            {
                string Lv_Result = Gv_cqModel.Pbc_INSERT_WEBAPI(param);
                string Lv_json = JsonConvert.SerializeObject(Lv_Result);
                return Ok(Lv_json);
            }
            catch (Exception ex)
            {
                return BadRequest(new { message = ex.Message }); // 回傳 400 BadRequest，包含錯誤訊息
            }
        }

        /// <summary>
        /// 【修改內部WEBAPI資料】
        /// </summary>
        [HttpPost("[action]")]
        public IActionResult API_UPDATE_WEBAPI([FromBody] input_Param param)
        {
            try
            {
                string Lv_Result = Gv_cqModel.Pbc_UPDATE_WEBAPI(param);
                string Lv_json = JsonConvert.SerializeObject(Lv_Result);
                return Ok(Lv_json);
            }
            catch (Exception ex)
            {
                return BadRequest(new { message = ex.Message }); // 回傳 400 BadRequest，包含錯誤訊息
            }
        }

        //////////////////////////////////////////////////////////////////////////

        /// <summary>
        /// 【取得內部WEBAPI人員權限資料】
        /// </summary>
        /// <returns></returns>
        [HttpGet]
        [Route("[action]")]
        public IActionResult API_GET_WEBAPI_PERMISSION_DATA([FromQuery] input_Param param)
        {
            try
            {
                output_Param Lv_Result = Gv_cqModel.Pbc_GET_WEBAPI_PERMISSION_DATA(param);
                string Lv_json = JsonConvert.SerializeObject(Lv_Result);
                return Ok(Lv_json);
            }
            catch (Exception ex)
            {
                return BadRequest(new { message = ex.Message }); // 回傳 400 BadRequest，包含錯誤訊息
            }
        }

        /// <summary>
        /// 【寫入內部WEBAPI人員權限資料】
        /// </summary>
        [HttpPost("[action]")]
        public IActionResult API_INSERT_WEBAPI_PERMISSION([FromBody] input_Param param)
        {
            try
            {
                string Lv_Result = Gv_cqModel.Pbc_INSERT_WEBAPI_PERMISSION(param);
                string Lv_json = JsonConvert.SerializeObject(Lv_Result);
                return Ok(Lv_json);
            }
            catch (Exception ex)
            {
                return BadRequest(new { message = ex.Message }); // 回傳 400 BadRequest，包含錯誤訊息
            }
        }

        /// <summary>
        /// 【修改內部WEBAPI人員權限資料】
        /// </summary>
        [HttpPost("[action]")]
        public IActionResult API_UPDATE_WEBAPI_PERMISSION([FromBody] input_Param param)
        {
            try
            {
                string Lv_Result = Gv_cqModel.Pbc_UPDATE_WEBAPI_PERMISSION(param);
                string Lv_json = JsonConvert.SerializeObject(Lv_Result);
                return Ok(Lv_json);
            }
            catch (Exception ex)
            {
                return BadRequest(new { message = ex.Message }); // 回傳 400 BadRequest，包含錯誤訊息
            }
        }

        //////////////////////////////////////////////////////////////////////////

        /// <summary>
        /// 【取得內部WEBAPI參數多階層白名單明細表資料】
        /// </summary>
        /// <returns></returns>
        [HttpGet]
        [Route("[action]")]
        public IActionResult API_GET_WEBAPI_FILTER_RULES_DATA([FromQuery] input_Param param)
        {
            try
            {
                output_Param Lv_Result = Gv_cqModel.Pbc_GET_WEBAPI_FILTER_RULES_DATA(param);
                string Lv_json = JsonConvert.SerializeObject(Lv_Result);
                return Ok(Lv_json);
            }
            catch (Exception ex)
            {
                return BadRequest(new { message = ex.Message }); // 回傳 400 BadRequest，包含錯誤訊息
            }
        }

        /// <summary>
        /// 【寫入內部WEBAPI參數多階層白名單明細表資料】
        /// </summary>
        [HttpPost("[action]")]
        public IActionResult API_INSERT_WEBAPI_FILTER_RULES([FromBody] input_Param param)
        {
            try
            {
                string Lv_Result = Gv_cqModel.Pbc_INSERT_FILTER_RULES(param);
                string Lv_json = JsonConvert.SerializeObject(Lv_Result);
                return Ok(Lv_json);
            }
            catch (Exception ex)
            {
                return BadRequest(new { message = ex.Message }); // 回傳 400 BadRequest，包含錯誤訊息
            }
        }

        /// <summary>
        /// 【修改內部WEBAPI參數多階層白名單明細表資料】
        /// </summary>
        [HttpPost("[action]")]
        public IActionResult API_UPDATE_WEBAPI_FILTER_RULES([FromBody] input_Param param)
        {
            try
            {
                string Lv_Result = Gv_cqModel.Pbc_UPDATE_FILTER_RULES(param);
                string Lv_json = JsonConvert.SerializeObject(Lv_Result);
                return Ok(Lv_json);
            }
            catch (Exception ex)
            {
                return BadRequest(new { message = ex.Message }); // 回傳 400 BadRequest，包含錯誤訊息
            }
        }

        /// <summary>
        /// 【刪除內部WEBAPI參數多階層白名單明細表資料】
        /// </summary>
        [HttpPost("[action]")]
        public IActionResult API_DELETE_WEBAPI_FILTER_RULES([FromBody] input_Param param)
        {
            try
            {
                string Lv_Result = Gv_cqModel.Pbc_DELETE_FILTER_RULES(param);
                string Lv_json = JsonConvert.SerializeObject(Lv_Result);
                return Ok(Lv_json);
            }
            catch (Exception ex)
            {
                return BadRequest(new { message = ex.Message }); // 回傳 400 BadRequest，包含錯誤訊息
            }
        }
        #endregion

        #region 操作紀錄
        /// <summary>
        /// 【取得操作紀錄資料】
        /// </summary>
        /// <returns></returns>
        [HttpGet]
        [Route("[action]")]
        public IActionResult API_GET_CALL_LOGS_DATA([FromQuery] input_Param param)
        {
            try
            {
                output_Param Lv_Result = Gv_cqModel.Pbc_GET_CALL_LOGS_DATA(param);
                string Lv_json = JsonConvert.SerializeObject(Lv_Result);
                return Ok(Lv_json);
            }
            catch (Exception ex)
            {
                return BadRequest(new { message = ex.Message }); // 回傳 400 BadRequest，包含錯誤訊息
            }
        }
        #endregion

        #region 緊急總開關 (系統全域設定)
        /// <summary>
        /// 【取得緊急總開關資料】
        /// </summary>
        /// <returns></returns>
        [HttpGet]
        [Route("[action]")]
        public IActionResult API_GET_SYSTEM_CONFIG_DATA([FromQuery] input_Param param)
        {
            try
            {
                output_Param Lv_Result = Gv_cqModel.Pbc_GET_SYSTEM_CONFIG_DATA(param);
                string Lv_json = JsonConvert.SerializeObject(Lv_Result);
                return Ok(Lv_json);
            }
            catch (Exception ex)
            {
                return BadRequest(new { message = ex.Message }); // 回傳 400 BadRequest，包含錯誤訊息
            }
        }

        /// <summary>
        /// 【修改緊急總開關資料】
        /// </summary>
        /// <returns>執行結果 JSON</returns>
        [HttpPost("[action]")]
        public IActionResult API_UPDATE_SYSTEM_CONFIG_DATA([FromBody] input_Param param)
        {
            try
            {
                string Lv_Result = Gv_cqModel.Pbc_UPDATE_SYSTEM_CONFIG(param);
                string Lv_json = JsonConvert.SerializeObject(Lv_Result);
                return Ok(Lv_json);
            }
            catch (Exception ex)
            {
                return BadRequest(new { message = ex.Message }); // 回傳 400 BadRequest，包含錯誤訊息
            }
        }
        #endregion
    }
}
