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

        #region APIM人員管理
        /// <summary>
        /// 【測試用 - 驗證 JWT】
        /// </summary>
        [HttpGet("[action]")]
        [Authorize] // 這行表示需要 JWT 驗證
        public IActionResult SecureEndpoint()
        {
            // 因為 Program.cs 設了 MapInboundClaims = false，這裡直接抓 ClaimTypes.Name 即可
            var Lv_userName = User.FindFirst(ClaimTypes.Name)?.Value ?? User.Identity?.Name;
            return Ok(new { message = "JWT 驗證成功！", user = Lv_userName });
        }

        /// <summary>
        /// 【取得登入資訊】
        /// </summary>
        [HttpPost("[action]")]
        public IActionResult API_GET_LOGIN_INFO([FromBody] input_Param param)
        {
            try
            {
                //執行Model的方法，驗證登入資訊，並回傳登入人員姓名
                DataTable Lv_Result = Gv_cqModel.Pbc_GET_LOGIN_INFO(param);
                string Lv_json = JsonConvert.SerializeObject(Lv_Result);

                //取得工號與姓名
                string Lv_empNo = (Lv_Result == null || Lv_Result.Rows.Count == 0) ? "" : Lv_Result.Rows[0]["EMPNO"]?.ToString() ?? "";
                string Lv_empName = (Lv_Result == null || Lv_Result.Rows.Count == 0) ? "" : Lv_Result.Rows[0]["NAME"]?.ToString() ?? "";

                //Claims 是 Token 裡的「身分資訊」
                var Lv_claims = new[]
                {
                    new Claim(ClaimTypes.NameIdentifier, Lv_empNo),
                    new Claim(ClaimTypes.Name, Lv_empName)
                };

                //設定 Access Token（存取權杖）與 Refresh Token（更新權杖）的有效期限
                var Lv_accessExpire = DateTime.UtcNow.AddMinutes(20);
                var Lv_refreshExpire = DateTime.UtcNow.AddDays(1);

                // 產生 Access Token 與 Refresh Token
                string Lv_jwt = GenerateJwtToken(Lv_claims, Lv_accessExpire);
                string Lv_jwtRefresh = GenerateJwtToken(Lv_claims, Lv_refreshExpire);

                // 寫入 HttpOnly Cookie
                SetAuthCookie("AuthToken", Lv_jwt, Lv_accessExpire);
                SetAuthCookie("RefreshToken", Lv_jwtRefresh, Lv_refreshExpire);

                return Ok(new
                {
                    UserInfo = Lv_json,
                    Token = Lv_jwt,
                    RefreshToken = Lv_jwtRefresh
                });
            }
            catch (Exception ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }

        /// <summary>
        /// 【取得後台人員資訊】
        /// </summary>
        /// <param name="param"></param>
        /// <returns></returns>
        [HttpGet]
        [Route("[action]")]
        public IActionResult API_GET_ADMINS_DATA([FromQuery] input_Param param)
        {
            try
            {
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
        [HttpPost("[action]")]
        public IActionResult API_INSERT_ADMINS_DATA([FromBody] input_Param param)
        {
            try
            {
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
        [HttpPost("[action]")]
        public IActionResult API_UPDATE_ADMINS_DATA([FromBody] input_Param param)
        {
            try
            {
                string Lv_Result = Gv_cqModel.Pbc_UPDATE_ADMINS_DATA_INFO(param);
                string Lv_json = JsonConvert.SerializeObject(Lv_Result);
                return Ok(Lv_json);
            }
            catch (Exception ex)
            {
                return BadRequest(new { message = ex.Message }); // 回傳 400 BadRequest，包含錯誤訊息
            }
        }

        /// <summary>
        /// 【短效期 TOKEN 交接】
        /// </summary>
        [HttpGet("[action]")]
        public IActionResult API_EXCHANGE_TOKEN()
        {
            try
            {
                //從 Cookie 取出短效期 Token，驗證存不存在
                var Lv_shortToken = Request.Cookies["AuthToken"];
                if (string.IsNullOrEmpty(Lv_shortToken))
                {
                    return Unauthorized(new { IsValid = false, Message = "交接憑證不存在，請重新登入！" });
                }

                // 驗證短效期 Token
                var Lv_principal = ValidateJwtToken(Lv_shortToken);

                // 驗證成功 → 簽發新的正式 Token
                var Lv_newExpire = DateTime.UtcNow.AddMinutes(20);
                var Lv_jwt = GenerateJwtToken(Lv_principal.Claims, Lv_newExpire);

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
        /// 【驗證 TOKEN】
        /// </summary>
        [HttpGet("[action]")]
        public IActionResult API_VALIDATE_TOKEN()
        {
            try
            {
                //從 Cookie 取出 Access Token
                var Lv_token = Request.Cookies["AuthToken"];
                if (string.IsNullOrEmpty(Lv_token))
                {
                    return Unauthorized(new { IsValid = false, Message = "登入憑證不存在或已過期，請重新登入！" });
                }

                //依照設定的簽章、金鑰等來驗證
                var Lv_principal = ValidateJwtToken(Lv_token);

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
        /// 【刷新 TOKEN】
        /// </summary>
        [HttpGet("[action]")]
        public IActionResult API_REFRESH_TOKEN()
        {
            try
            {
                //從 Cookie 取出 Refresh Token
                var Lv_refreshToken = Request.Cookies["RefreshToken"];
                if (string.IsNullOrEmpty(Lv_refreshToken))
                {
                    return Unauthorized(new { IsValid = false, Message = "Refresh Token 不存在，請重新登入！" });
                }

                //依照設定的簽章、金鑰等來驗證
                var Lv_principal = ValidateJwtToken(Lv_refreshToken);

                // 驗證成功 → 簽發新的 Access Token
                var Lv_newExpire = DateTime.UtcNow.AddMinutes(20);
                var Lv_newJwt = GenerateJwtToken(Lv_principal.Claims, Lv_newExpire);

                // 存入 HttpOnly Cookie
                SetAuthCookie("AuthToken", Lv_newJwt, Lv_newExpire);

                return Ok(new { IsValid = true, Message = "Access Token 已刷新", Token = Lv_newJwt });
            }
            catch
            {
                return Unauthorized(new { IsValid = false, Message = "Refresh Token 已過期或無效，請重新登入！" });
            }
        }

        /// <summary>
        /// 【清除 TOKEN】
        /// </summary>
        [HttpGet("[action]")]
        public IActionResult API_REMOVE_TOKEN()
        {
            try
            {
                //清除 HttpOnly Cookie (AuthToken)以及如果有 Refresh Token，也一併清除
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
        /// 【產生JWT Token】
        /// </summary>
        /// <param name="claims"></param>
        /// <param name="expires"></param>
        /// <returns></returns>
        private string GenerateJwtToken(IEnumerable<Claim> claims, DateTime expires)
        {
            var Lv_key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(Gv_SEC_KEY));
            var Lv_creds = new SigningCredentials(Lv_key, SecurityAlgorithms.HmacSha256);

            var Lv_token = new JwtSecurityToken(
                issuer: "APIMWEB",
                audience: "APIM_WEBAPI",
                claims: claims,
                expires: expires,
                signingCredentials: Lv_creds);

            return new JwtSecurityTokenHandler().WriteToken(Lv_token);
        }

        /// <summary>
        /// 【驗證JWT Token】
        /// </summary>
        /// <param name="token"></param>
        /// <returns></returns>
        private ClaimsPrincipal ValidateJwtToken(string token)
        {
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
                ValidAudience = "APIM_WEBAPI",
                ValidateLifetime = true,
                IssuerSigningKey = Lv_key,
                ValidateIssuerSigningKey = true,
                ClockSkew = TimeSpan.Zero
            };

            return Lv_tokenHandler.ValidateToken(token, Lv_validationParameters, out _);
        }

        /// <summary>
        /// 【設定Cookie】
        /// </summary>
        /// <param name="cookieName"></param>
        /// <param name="tokenValue"></param>
        /// <param name="expires"></param>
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

        /// <summary>
        /// 【取得MCP廠商明細檔金鑰資料】
        /// </summary>
        /// <param name="param"></param>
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

        #region 內部WEBAPI註冊管理
        /// <summary>
        /// 【取得內部WEBAPI資料】
        /// </summary>
        /// <param name="param"></param>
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

        /// <summary>
        /// 【取得內部WEBAPI人員權限資料】
        /// </summary>
        /// <param name="param"></param>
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

        /// <summary>
        /// 【取得內部WEBAPI參數多階層白名單明細表資料】
        /// </summary>
        /// <param name="param"></param>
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
    }
}
