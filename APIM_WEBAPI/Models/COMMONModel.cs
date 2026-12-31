using System.ComponentModel;
using System.Data;
using System.Security.Cryptography;
using System.Text;

namespace APIM_WEBAPI.Models
{
    public class COMMONModel : WSHELPER
    {
        #region 全域變數與建構子
        string Gv_sORG_ID;

        public COMMONModel(string ORG_ID = "1")
        {
            Gv_sORG_ID = ORG_ID;
        }
        #endregion

        #region 後台人員管理
        /// <summary>
        /// 【取得登入資訊】
        /// </summary>
        /// <returns></returns>
        public DataTable Pbc_GET_LOGIN_INFO(input_Param param)
        {
            //先呼叫BASE_WEBAPI驗證帳號正確性
            DataTable Lv_sRESULT = new DataTable();

            //一般登入、LOGIN頁面的登入驗證
            string Lv_sVERIFY = GetLOGIN_DATA(Gv_sORG_ID, param.EMPNO, param.PWD, param.LOGIN_FM);
            switch (Lv_sVERIFY)
            {
                case "":
                    throw new Exception("無回應資料，請重新確認！");
                case "N":
                    throw new Exception("密碼錯誤，請重新確認！");
                case "X":
                    throw new Exception("帳號不存在，請重新確認！");
                case "C":
                    throw new Exception("帳號停用，請重新確認！");
                case "O":
                    throw new Exception("其他錯誤，請重新確認！");
                case "Y":
                    Lv_sRESULT = GetData_MySQL(Pbc_GET_LOGIN_INFO_SQL(param));
                    if (Lv_sRESULT.Rows.Count == 0)
                    {
                        throw new Exception("帳號不存在或沒有權限，請重新確認！");
                    }
                    break;
            }

            return Lv_sRESULT;
        }
        public string Pbc_GET_LOGIN_INFO_SQL(input_Param param)
        {
            string Lv_sSQL = $@"SELECT A.EMPNO, 
                                       A.NAME,
                                       CASE WHEN B.EMPNO IS NOT NULL THEN 'Y' ELSE 'N' END AS IS_ADMIN
                                  FROM CENTRAL_SJ.PS_EMPLOYEE_ALL A
                                  LEFT JOIN APIM.APIM_ADMINS B
                                    ON A.EMPNO = B.EMPNO
                                   AND B.STATUS = 'ACTIVE'
                                 WHERE A.ORG_ID = {Gv_sORG_ID}
                                   AND A.EMPNO = '{param.EMPNO}'
                                   AND A.LEV_DATE IS NULL";
            return Lv_sSQL;
        }

        /// <summary>
        /// 【取得員工在職/離職狀態（換發 Token 專用）】
        /// </summary>
        /// <param name="empNo"></param>
        /// <returns></returns>
        public bool Pbc_IS_EMPLOYEE_ACTIVE(string EMPNO)
        {
            string Lv_sSQL = $@"SELECT COUNT(1) 
                                  FROM CENTRAL_SJ.PS_EMPLOYEE_ALL 
                                 WHERE ORG_ID = {Gv_sORG_ID} 
                                   AND EMPNO = '{EMPNO}' 
                                   AND LEV_DATE IS NULL";
            string Lv_count = GetSingleDATA_WEB_MySQL(Lv_sSQL);
            return int.TryParse(Lv_count, out int count) && count > 0;
        }

        /// <summary>
        /// 【取得後台人員資訊】
        /// </summary>
        /// <returns></returns>
        public output_Param Pbc_GET_ADMINS_DATA(input_Param param)
        {
            output_Param Lv_sRESULT = new output_Param();

            //初始SQL
            Lv_sRESULT.SQL = Pbc_GET_ADMINS_DATA_SQL(param);

            //開始取得資料並回傳
            Lv_sRESULT.DATA = GetData_MySQL(GetFinalSQL_MySQL(param.PAGEINDEX, param.ROWNUM, Lv_sRESULT.SQL));

            return Lv_sRESULT;
        }
        public string Pbc_GET_ADMINS_DATA_SQL(input_Param param)
        {
            string Lv_sSQL = $@"SELECT A.EMPNO,
                                       B.NAME,
                                       A.STATUS,
                                       A.CREATION_DATE,
                                       CONCAT(A.CREATED_BY, ' (', C.NAME, ')') AS CREATED_BY,
                                       A.LAST_UPDATE_DATE,
                                       CONCAT(A.LAST_UPDATED_BY, '(', D.NAME, ')') AS LAST_UPDATED_BY
                                  FROM APIM.APIM_ADMINS A
                                  LEFT JOIN CENTRAL_SJ.PS_EMPLOYEE_ALL B
                                    ON A.EMPNO = B.EMPNO
                                   AND B.ORG_ID = {Gv_sORG_ID}
                                  LEFT JOIN CENTRAL_SJ.PS_EMPLOYEE_ALL C
                                    ON A.CREATED_BY = C.EMPNO
                                   AND C.ORG_ID = {Gv_sORG_ID}
                                  LEFT JOIN CENTRAL_SJ.PS_EMPLOYEE_ALL D
                                    ON A.LAST_UPDATED_BY = D.EMPNO
                                   AND D.ORG_ID = {Gv_sORG_ID}";
            return Lv_sSQL;
        }

        /// <summary>
        /// 【寫入後台人員資訊】
        /// </summary>
        /// <returns></returns>
        public string Pbc_INSERT_ADMINS_DATA(input_Param param)
        {
            //先進行參數檢核
            if (string.IsNullOrEmpty(param.EMPNO))
            {
                throw new Exception("人員工號不可為空值，請重新確認！");
            }
            if (string.IsNullOrEmpty(param.STATUS))
            {
                throw new Exception("狀態不可為空值，請重新確認！");
            }

            //驗證是否真的有該人員工號
            string Lv_sSQL_VERIFY = $@"SELECT NAME
                                         FROM CENTRAL_SJ.PS_EMPLOYEE_ALL
                                        WHERE ORG_ID = {Gv_sORG_ID}
                                          AND EMPNO = '{param.EMPNO}'";
            string Lv_sNAME = GetSingleDATA_WEB_MySQL(Lv_sSQL_VERIFY);
            if (string.IsNullOrEmpty(Lv_sNAME))
            {
                throw new Exception("查無此員工，不得寫入資料！");
            }

            //開始寫入資料
            string Lv_sSQL = Pbc_INSERT_ADMINS_DATA_SQL(param);
            string Lv_sRESULT = EXECSQL_WEB(new string[] { Lv_sSQL });
            return Lv_sRESULT;
        }
        public string Pbc_INSERT_ADMINS_DATA_SQL(input_Param param)
        {
            string Lv_sSQL = $@"INSERT INTO APIM.APIM_ADMINS
                                (EMPNO, STATUS, CREATION_DATE, CREATED_BY, LAST_UPDATE_DATE, LAST_UPDATED_BY)
                                VALUES ('{param.EMPNO}', '{param.STATUS}', SYSDATE(), '{param.LAST_UPDATED_BY}', SYSDATE(), '{param.LAST_UPDATED_BY}')";
            return Lv_sSQL;
        }

        /// <summary>
        /// 【修改後台人員資訊】
        /// </summary>
        /// <returns></returns>
        public string Pbc_UPDATE_ADMINS_DATA_INFO(input_Param param)
        {
            //先進行參數檢核
            if (string.IsNullOrEmpty(param.EMPNO))
            {
                throw new Exception("人員工號不可為空值，請重新確認！");
            }
            if (string.IsNullOrEmpty(param.STATUS))
            {
                throw new Exception("狀態不可為空值，請重新確認！");
            }

            //驗證是否真的有該人員工號
            string Lv_sSQL_VERIFY = $@"SELECT NAME
                                         FROM CENTRAL_SJ.PS_EMPLOYEE_ALL
                                        WHERE ORG_ID = {Gv_sORG_ID}
                                          AND EMPNO = '{param.EMPNO}'";
            string Lv_sNAME = GetSingleDATA_WEB_MySQL(Lv_sSQL_VERIFY);
            if (string.IsNullOrEmpty(Lv_sNAME))
            {
                throw new Exception("查無此員工，無法修改資料！");
            }

            //開始修改資料
            string Lv_sSQL = Pbc_UPDATE_ADMINS_DATA_SQL(param);
            string Lv_sRESULT = EXECSQL_WEB(new string[] { Lv_sSQL });
            return Lv_sRESULT;
        }
        public string Pbc_UPDATE_ADMINS_DATA_SQL(input_Param param)
        {
            string Lv_sSQL = $@"UPDATE APIM.APIM_ADMINS
                                   SET STATUS = '{param.STATUS}',
                                       LAST_UPDATE_DATE = SYSDATE(),
                                       LAST_UPDATED_BY = '{param.LAST_UPDATED_BY}'
                                 WHERE EMPNO = '{param.EMPNO}'";
            return Lv_sSQL;
        }
        #endregion

        #region MCP廠商管理
        /// <summary>
        /// 【取得MCP廠商主檔資料】
        /// </summary>
        /// <returns></returns>
        public output_Param Pbc_GET_PROVIDERS_DATA(input_Param param)
        {
            output_Param Lv_sRESULT = new output_Param();

            //初始SQL
            Lv_sRESULT.SQL = Pbc_GET_PROVIDERS_DATA_SQL(param);

            //開始取得資料並回傳
            Lv_sRESULT.DATA = GetData_MySQL(GetFinalSQL_MySQL(param.PAGEINDEX, param.ROWNUM, Lv_sRESULT.SQL));

            return Lv_sRESULT;
        }
        public string Pbc_GET_PROVIDERS_DATA_SQL(input_Param param)
        {
            string Lv_sSQL = $@"SELECT A.PROVIDER_CODE,
                                       A.PROVIDER_NAME,
                                       A.CONTACT_EMAIL,
                                       A.STATUS,
                                       A.CREATION_DATE,
                                       CONCAT(A.CREATED_BY, ' (', B.NAME, ')') AS CREATED_BY,
                                       A.LAST_UPDATE_DATE,
                                       CONCAT(A.LAST_UPDATED_BY, '(', C.NAME, ')') AS LAST_UPDATED_BY
                                  FROM APIM.APIM_PROVIDERS A
                                  LEFT JOIN CENTRAL_SJ.PS_EMPLOYEE_ALL B
                                    ON A.CREATED_BY = B.EMPNO
                                   AND B.ORG_ID = {Gv_sORG_ID}
                                  LEFT JOIN CENTRAL_SJ.PS_EMPLOYEE_ALL C
                                    ON A.LAST_UPDATED_BY = C.EMPNO
                                   AND C.ORG_ID = {Gv_sORG_ID}";
            return Lv_sSQL;
        }

        /// <summary>
        /// 【寫入MCP廠商主檔資料】
        /// </summary>
        /// <returns></returns>
        public string Pbc_INSERT_PROVIDERS_DATA(input_Param param)
        {
            //先進行參數檢核
            if (string.IsNullOrEmpty(param.PROVIDER_CODE))
            {
                throw new Exception("廠商代碼不可為空值，請重新確認！");
            }
            if (string.IsNullOrEmpty(param.PROVIDER_NAME))
            {
                throw new Exception("廠商名稱不可為空值，請重新確認！");
            }
            if (string.IsNullOrEmpty(param.STATUS))
            {
                throw new Exception("狀態不可為空值，請重新確認！");
            }

            //開始寫入資料
            string Lv_sSQL = Pbc_INSERT_PROVIDERS_DATA_SQL(param);
            string Lv_sRESULT = EXECSQL_WEB(new string[] { Lv_sSQL });
            return Lv_sRESULT;
        }
        public string Pbc_INSERT_PROVIDERS_DATA_SQL(input_Param param)
        {
            string Lv_sSQL = $@"INSERT INTO APIM.APIM_PROVIDERS
                                (PROVIDER_CODE, PROVIDER_NAME, CONTACT_EMAIL, STATUS, CREATION_DATE, CREATED_BY, LAST_UPDATE_DATE, LAST_UPDATED_BY)
                                SELECT CONCAT('VC', LPAD(IFNULL(SUBSTR(MAX(PROVIDER_CODE), 3) + 1, 1), 3, '0')) AS SEQ, 
                                       '{param.PROVIDER_NAME}',
                                       '{param.CONTACT_EMAIL}',
                                       '{param.STATUS}',
                                       SYSDATE(),
                                       '{param.LAST_UPDATED_BY}',
                                       SYSDATE(),
                                       '{param.LAST_UPDATED_BY}'
                                  FROM APIM.APIM_PROVIDERS";
            return Lv_sSQL;
        }

        /// <summary>
        /// 【修改MCP廠商主檔資料】
        /// </summary>
        /// <returns></returns>
        public string Pbc_UPDATE_PROVIDERS_DATA(input_Param param)
        {
            //先進行參數檢核
            if (string.IsNullOrEmpty(param.PROVIDER_CODE))
            {
                throw new Exception("廠商代碼不可為空值，請重新確認！");
            }
            if (string.IsNullOrEmpty(param.PROVIDER_NAME))
            {
                throw new Exception("廠商名稱不可為空值，請重新確認！");
            }
            if (string.IsNullOrEmpty(param.STATUS))
            {
                throw new Exception("狀態不可為空值，請重新確認！");
            }

            //開始修改資料
            string Lv_sSQL = Pbc_UPDATE_PROVIDERS_DATA_SQL(param);
            string Lv_sRESULT = EXECSQL_WEB(new string[] { Lv_sSQL });
            return Lv_sRESULT;
        }
        public string Pbc_UPDATE_PROVIDERS_DATA_SQL(input_Param param)
        {
            string Lv_sSQL = $@"UPDATE APIM.APIM_PROVIDERS
                                   SET PROVIDER_NAME = '{param.PROVIDER_NAME}',
                                       CONTACT_EMAIL = '{param.CONTACT_EMAIL}',
                                       STATUS = '{param.STATUS}',
                                       LAST_UPDATE_DATE = SYSDATE(),
                                       LAST_UPDATED_BY = '{param.LAST_UPDATED_BY}'
                                 WHERE PROVIDER_CODE = '{param.PROVIDER_CODE}'";
            return Lv_sSQL;
        }

        //////////////////////////////////////////////////////////////////////////

        /// <summary>
        /// 【取得MCP廠商明細檔金鑰資料】
        /// </summary>
        /// <returns></returns>
        public output_Param Pbc_GET_PROVIDERS_KEYS_DATA(input_Param param)
        {
            output_Param Lv_sRESULT = new output_Param();

            //初始SQL
            Lv_sRESULT.SQL = Pbc_GET_PROVIDERS_KEYS_DATA_SQL(param);

            //開始取得資料並回傳
            Lv_sRESULT.DATA = GetData_MySQL(GetFinalSQL_MySQL(param.PAGEINDEX, param.ROWNUM, Lv_sRESULT.SQL));

            return Lv_sRESULT;
        }
        public string Pbc_GET_PROVIDERS_KEYS_DATA_SQL(input_Param param)
        {
            string Lv_sSQL = $@"SELECT A.KEY_ID,
                                       A.KEY_NAME,
                                       A.KEY_PREFIX,
                                       A.RATE_LIMIT_PER_MIN,
                                       A.STATUS,
                                       A.CREATION_DATE,
                                       CONCAT(A.CREATED_BY, ' (', B.NAME, ')') AS CREATED_BY,
                                       A.LAST_UPDATE_DATE,
                                       CONCAT(A.LAST_UPDATED_BY, '(', C.NAME, ')') AS LAST_UPDATED_BY
                                  FROM APIM.APIM_PROVIDERS_KEYS A
                                  LEFT JOIN CENTRAL_SJ.PS_EMPLOYEE_ALL B
                                    ON A.CREATED_BY = B.EMPNO
                                   AND B.ORG_ID = {Gv_sORG_ID}
                                  LEFT JOIN CENTRAL_SJ.PS_EMPLOYEE_ALL C
                                    ON A.LAST_UPDATED_BY = C.EMPNO
                                   AND C.ORG_ID = {Gv_sORG_ID}
                                 WHERE A.PROVIDER_CODE = '{param.PROVIDER_CODE}'";
            return Lv_sSQL;
        }

        /// <summary>
        /// 【寫入MCP廠商明細檔金鑰資料】
        /// </summary>
        /// <param name="param"></param>
        /// <returns></returns>
        public string Pbc_INSERT_PROVIDERS_KEYS_DATA(input_Param param)
        {
            //先進行參數檢核
            if (string.IsNullOrEmpty(param.PROVIDER_CODE))
            {
                throw new Exception("廠商代碼不可為空值，請重新確認！");
            }
            if (string.IsNullOrEmpty(param.KEY_NAME))
            {
                throw new Exception("金鑰名稱不可為空值，請重新確認！");
            }
            if (string.IsNullOrEmpty(param.STATUS))
            {
                throw new Exception("狀態不可為空值，請重新確認！");
            }

            //產生完整明碼金鑰、前16碼前綴、以及 SHA-256 雜湊指紋
            var (Lv_sRawKey, Lv_sPrefix, Lv_sHash) = GenerateNewApiKey();

            //開始寫入資料
            string Lv_sSQL = Pbc_INSERT_PROVIDERS_KEYS_DATA_SQL(param, Lv_sPrefix, Lv_sHash);
            string Lv_sRESULT = EXECSQL_WEB(new string[] { Lv_sSQL });
            return Lv_sRawKey;
        }
        public string Pbc_INSERT_PROVIDERS_KEYS_DATA_SQL(input_Param param, string prefix, string hash)
        {
            string Lv_sSQL = $@"INSERT INTO APIM.APIM_PROVIDERS_KEYS 
                                (PROVIDER_CODE, KEY_NAME, KEY_PREFIX, KEY_HASH, RATE_LIMIT_PER_MIN, STATUS, CREATION_DATE, CREATED_BY, LAST_UPDATE_DATE, LAST_UPDATED_BY)
                                VALUES ('{param.PROVIDER_CODE}', '{param.KEY_NAME}', '{prefix}', '{hash}', {param.RATE_LIMIT_PER_MIN}, 'ACTIVE', SYSDATE(), '{param.LAST_UPDATED_BY}', SYSDATE(), '{param.LAST_UPDATED_BY}')";
            return Lv_sSQL;
        }

        /// <summary>
        /// 【修改MCP廠商明細檔金鑰資料】
        /// </summary>
        /// <returns></returns>
        public string Pbc_UPDATE_PROVIDERS_KEYS_DATA(input_Param param)
        {
            //先進行參數檢核
            if (string.IsNullOrEmpty(param.PROVIDER_CODE))
            {
                throw new Exception("廠商代碼不可為空值，請重新確認！");
            }
            if (string.IsNullOrEmpty(param.KEY_NAME))
            {
                throw new Exception("金鑰名稱不可為空值，請重新確認！");
            }
            if (string.IsNullOrEmpty(param.KEY_ID))
            {
                throw new Exception("廠商金鑰編號不可為空值，請重新確認！");
            }
            if (string.IsNullOrEmpty(param.STATUS))
            {
                throw new Exception("狀態不可為空值，請重新確認！");
            }

            //開始修改資料
            string Lv_sSQL = Pbc_UPDATE_PROVIDERS_KEYS_DATA_SQL(param);
            string Lv_sRESULT = EXECSQL_WEB(new string[] { Lv_sSQL });
            return Lv_sRESULT;
        }
        public string Pbc_UPDATE_PROVIDERS_KEYS_DATA_SQL(input_Param param)
        {
            string Lv_sSQL = $@"UPDATE APIM.APIM_PROVIDERS_KEYS
                                   SET KEY_NAME = '{param.KEY_NAME}',
                                       RATE_LIMIT_PER_MIN = {param.RATE_LIMIT_PER_MIN},
                                       STATUS = '{param.STATUS}',
                                       LAST_UPDATE_DATE = SYSDATE(),
                                       LAST_UPDATED_BY = '{param.LAST_UPDATED_BY}'
                                 WHERE PROVIDER_CODE = '{param.PROVIDER_CODE}'
                                   AND KEY_ID = '{param.KEY_ID}'";
            return Lv_sSQL;
        }

        /// <summary>
        /// 【產生完整明碼金鑰、前16碼前綴、以及 SHA-256 雜湊指紋】
        /// </summary>
        /// <returns></returns>
        public (string RawKey, string Prefix, string Hash) GenerateNewApiKey()
        {
            // 產生 32 碼安全隨機字串 + 前綴 = 41 碼完整明碼
            string Lv_randomPart = RandomNumberGenerator.GetHexString(32, lowercase: true);
            string Lv_rawKey = $"mcp_live_{Lv_randomPart}";
            string Lv_prefix = Lv_rawKey[..16];
            string Lv_hash = ComputeSha256Hash(Lv_rawKey);

            return (Lv_rawKey, Lv_prefix, Lv_hash);
        }
        public string ComputeSha256Hash(string rawKey)
        {
            byte[] Lv_hashBytes = SHA256.HashData(Encoding.UTF8.GetBytes(rawKey));
            return Convert.ToHexStringLower(Lv_hashBytes);
        }
        #endregion

        #region 內部WEBAPI註冊管理、權限管理
        /// <summary>
        /// 【取得內部WEBAPI資料】
        /// </summary>
        /// <returns></returns>
        public output_Param Pbc_GET_WEBAPI_DATA(input_Param param)
        {
            output_Param Lv_sRESULT = new output_Param();

            //初始SQL
            Lv_sRESULT.SQL = Pbc_GET_WEBAPI_DATA_SQL(param);

            //開始取得資料並回傳
            Lv_sRESULT.DATA = GetData_MySQL(GetFinalSQL_MySQL(param.PAGEINDEX, param.ROWNUM, Lv_sRESULT.SQL));

            return Lv_sRESULT;
        }
        public string Pbc_GET_WEBAPI_DATA_SQL(input_Param param)
        {
            string Lv_sSQL = $@"SELECT A.API_CODE,
                                       A.API_NAME,
                                       A.TARGET_URL,
                                       A.HTTP_METHOD,
                                       A.RATE_LIMIT_PER_MIN,
                                       A.STATUS,
                                       A.CREATION_DATE,
                                       CONCAT(A.CREATED_BY, ' (', B.NAME, ')') AS CREATED_BY,
                                       A.LAST_UPDATE_DATE,
                                       CONCAT(A.LAST_UPDATED_BY, '(', C.NAME, ')') AS LAST_UPDATED_BY
                                  FROM APIM.APIM_WEB_APIS A
                                  LEFT JOIN CENTRAL_SJ.PS_EMPLOYEE_ALL B
                                    ON A.CREATED_BY = B.EMPNO
                                   AND B.ORG_ID = {Gv_sORG_ID}
                                  LEFT JOIN CENTRAL_SJ.PS_EMPLOYEE_ALL C
                                    ON A.LAST_UPDATED_BY = C.EMPNO
                                   AND C.ORG_ID = {Gv_sORG_ID}";
            return Lv_sSQL;
        }

        /// <summary>
        /// 【寫入內部WEBAPI資料】
        /// </summary>
        /// <returns></returns>
        public string Pbc_INSERT_WEBAPI(input_Param param)
        {
            //先進行參數檢核
            if (string.IsNullOrEmpty(param.API_CODE))
            {
                throw new Exception("API代號不可為空值，請重新確認！");
            }
            if (string.IsNullOrEmpty(param.API_NAME))
            {
                throw new Exception("API名稱不可為空值，請重新確認！");
            }
            if (string.IsNullOrEmpty(param.TARGET_URL))
            {
                throw new Exception("API請求位址URL不可為空值，請重新確認！");
            }
            if (string.IsNullOrEmpty(param.HTTP_METHOD))
            {
                throw new Exception("API HTTP 方法不可為空值，請重新確認！");
            }
            if (string.IsNullOrEmpty(param.STATUS))
            {
                throw new Exception("狀態不可為空值，請重新確認！");
            }

            //開始寫入資料
            string Lv_sSQL = Pbc_INSERT_WEBAPI_SQL(param);
            string Lv_sRESULT = EXECSQL_WEB(new string[] { Lv_sSQL });
            return Lv_sRESULT;
        }
        public string Pbc_INSERT_WEBAPI_SQL(input_Param param)
        {
            string Lv_sSQL = $@"INSERT INTO APIM.APIM_WEB_APIS
                                (API_CODE, API_NAME, TARGET_URL, HTTP_METHOD, RATE_LIMIT_PER_MIN, STATUS, CREATION_DATE, CREATED_BY, LAST_UPDATE_DATE, LAST_UPDATED_BY)
                                VALUES('{param.API_CODE}', 
                                       '{param.API_NAME}',
                                       '{param.TARGET_URL}',
                                       '{param.HTTP_METHOD}',
                                       '{param.RATE_LIMIT_PER_MIN}',
                                       '{param.STATUS}',
                                       SYSDATE(),
                                       '{param.LAST_UPDATED_BY}',
                                       SYSDATE(),
                                       '{param.LAST_UPDATED_BY}')";
            return Lv_sSQL;
        }

        /// <summary>
        /// 【修改內部WEBAPI資料】
        /// </summary>
        /// <returns></returns>
        public string Pbc_UPDATE_WEBAPI(input_Param param)
        {
            //先進行參數檢核
            if (string.IsNullOrEmpty(param.API_CODE))
            {
                throw new Exception("API代號不可為空值，請重新確認！");
            }
            if (string.IsNullOrEmpty(param.API_NAME))
            {
                throw new Exception("API名稱不可為空值，請重新確認！");
            }
            if (string.IsNullOrEmpty(param.TARGET_URL))
            {
                throw new Exception("API請求位址URL不可為空值，請重新確認！");
            }
            if (string.IsNullOrEmpty(param.HTTP_METHOD))
            {
                throw new Exception("API HTTP 方法不可為空值，請重新確認！");
            }
            if (string.IsNullOrEmpty(param.STATUS))
            {
                throw new Exception("狀態不可為空值，請重新確認！");
            }

            //開始修改資料
            string Lv_sSQL = Pbc_UPDATE_WEBAPI_SQL(param);
            string Lv_sRESULT = EXECSQL_WEB(new string[] { Lv_sSQL });
            return Lv_sRESULT;
        }
        public string Pbc_UPDATE_WEBAPI_SQL(input_Param param)
        {
            string Lv_sSQL = $@"UPDATE APIM.APIM_WEB_APIS
                                   SET API_NAME = '{param.API_NAME}',
                                       TARGET_URL = '{param.TARGET_URL}',
                                       HTTP_METHOD = '{param.HTTP_METHOD}',
                                       RATE_LIMIT_PER_MIN = {param.RATE_LIMIT_PER_MIN},
                                       STATUS = '{param.STATUS}',
                                       LAST_UPDATE_DATE = SYSDATE(),
                                       LAST_UPDATED_BY = '{param.LAST_UPDATED_BY}'
                                 WHERE API_CODE = '{param.API_CODE}'";
            return Lv_sSQL;
        }

        //////////////////////////////////////////////////////////////////////////

        /// <summary>
        /// 【取得內部WEBAPI人員權限資料】
        /// </summary>
        /// <returns></returns>
        public output_Param Pbc_GET_WEBAPI_PERMISSION_DATA(input_Param param)
        {
            output_Param Lv_sRESULT = new output_Param();

            //初始SQL
            Lv_sRESULT.SQL = Pbc_GET_WEBAPI_PERMISSION_DATA_SQL(param);

            //開始取得資料並回傳
            Lv_sRESULT.DATA = GetData_MySQL(GetFinalSQL_MySQL(param.PAGEINDEX, param.ROWNUM, Lv_sRESULT.SQL));

            return Lv_sRESULT;
        }
        public string Pbc_GET_WEBAPI_PERMISSION_DATA_SQL(input_Param param)
        {
            string Lv_sSQL = $@"SELECT A.PERM_ID,
                                       A.EMPNO,
                                       B.NAME,
                                       A.STATUS
                                  FROM APIM.APIM_USER_API_PERMISSIONS A
                                  LEFT JOIN CENTRAL_SJ.PS_EMPLOYEE_ALL B
                                    ON A.EMPNO = B.EMPNO
                                   AND B.ORG_ID = {Gv_sORG_ID}
                                 WHERE A.API_CODE = '{param.API_CODE}'";
            return Lv_sSQL;
        }

        /// <summary>
        /// 【寫入內部WEBAPI人員權限資料】
        /// </summary>
        /// <returns></returns>
        public string Pbc_INSERT_WEBAPI_PERMISSION(input_Param param)
        {
            //先進行參數檢核
            if (string.IsNullOrEmpty(param.EMPNO))
            {
                throw new Exception("員工工號不可為空值，請重新確認！");
            }
            if (string.IsNullOrEmpty(param.API_CODE))
            {
                throw new Exception("API代號不可為空值，請重新確認！");
            }
            if (string.IsNullOrEmpty(param.STATUS))
            {
                throw new Exception("狀態不可為空值，請重新確認！");
            }

            //開始寫入資料
            string Lv_sSQL = Pbc_INSERT_WEBAPI_PERMISSION_SQL(param);
            string Lv_sRESULT = EXECSQL_WEB(new string[] { Lv_sSQL });
            return Lv_sRESULT;
        }
        public string Pbc_INSERT_WEBAPI_PERMISSION_SQL(input_Param param)
        {
            string Lv_sSQL = $@"INSERT INTO APIM.APIM_USER_API_PERMISSIONS
                                (EMPNO, API_CODE, STATUS, CREATION_DATE, CREATED_BY, LAST_UPDATE_DATE, LAST_UPDATED_BY)
                                VALUES('{param.EMPNO}', 
                                       '{param.API_CODE}',
                                       '{param.STATUS}',
                                       SYSDATE(),
                                       '{param.LAST_UPDATED_BY}',
                                       SYSDATE(),
                                       '{param.LAST_UPDATED_BY}')";
            return Lv_sSQL;
        }

        /// <summary>
        /// 【修改內部WEBAPI人員權限資料】
        /// </summary>
        /// <returns></returns>
        public string Pbc_UPDATE_WEBAPI_PERMISSION(input_Param param)
        {
            //先進行參數檢核
            if (string.IsNullOrEmpty(param.EMPNO))
            {
                throw new Exception("員工工號不可為空值，請重新確認！");
            }
            if (string.IsNullOrEmpty(param.API_CODE))
            {
                throw new Exception("API代號不可為空值，請重新確認！");
            }
            if (string.IsNullOrEmpty(param.STATUS))
            {
                throw new Exception("狀態不可為空值，請重新確認！");
            }

            //開始修改資料
            string Lv_sSQL = Pbc_UPDATE_WEBAPI_PERMISSION_SQL(param);
            string Lv_sRESULT = EXECSQL_WEB(new string[] { Lv_sSQL });
            return Lv_sRESULT;
        }
        public string Pbc_UPDATE_WEBAPI_PERMISSION_SQL(input_Param param)
        {
            string Lv_sSQL = $@"UPDATE APIM.APIM_USER_API_PERMISSIONS
                                   SET STATUS = '{param.STATUS}',
                                       LAST_UPDATE_DATE = SYSDATE(),
                                       LAST_UPDATED_BY = '{param.LAST_UPDATED_BY}'
                                 WHERE API_CODE = '{param.API_CODE}'
                                   AND EMPNO = '{param.EMPNO}'";
            return Lv_sSQL;
        }

        //////////////////////////////////////////////////////////////////////////

        /// <summary>
        /// 【取得內部WEBAPI參數多階層白名單明細表資料】
        /// </summary>
        /// <returns></returns>
        public output_Param Pbc_GET_WEBAPI_FILTER_RULES_DATA(input_Param param)
        {
            output_Param Lv_sRESULT = new output_Param();

            //初始SQL
            Lv_sRESULT.SQL = Pbc_GET_WEBAPI_FILTER_RULES_DATA_SQL(param);

            //開始取得資料並回傳
            Lv_sRESULT.DATA = GetData_MySQL(GetFinalSQL_MySQL(param.PAGEINDEX, param.ROWNUM, Lv_sRESULT.SQL));

            return Lv_sRESULT;
        }
        public string Pbc_GET_WEBAPI_FILTER_RULES_DATA_SQL(input_Param param)
        {
            string Lv_sSQL = $@"SELECT RULE_ID, PERM_ID, RULE_GROUP, PARAM_KEY, PARAM_VALUE
                                  FROM APIM.APIM_USER_API_FILTER_RULES
                                 WHERE PERM_ID = '{param.PERM_ID}'";
            return Lv_sSQL;
        }

        /// <summary>
        /// 【寫入內部WEBAPI參數多階層白名單明細表資料】
        /// </summary>
        /// <returns></returns>
        public string Pbc_INSERT_FILTER_RULES(input_Param param)
        {
            //先進行參數檢核
            if (string.IsNullOrEmpty(param.PERM_ID))
            {
                throw new Exception("關聯主表不可為空值，請重新確認！");
            }
            if (string.IsNullOrEmpty(param.RULE_GROUP))
            {
                throw new Exception("條件群組編號不可為空值，請重新確認！");
            }
            if (string.IsNullOrEmpty(param.PARAM_KEY))
            {
                throw new Exception("WebAPI參數名稱不可為空值，請重新確認！");
            }
            if (string.IsNullOrEmpty(param.PARAM_VALUE))
            {
                throw new Exception("允許的參數值不可為空值，請重新確認！");
            }

            //開始寫入資料
            string Lv_sSQL = Pbc_INSERT_FILTER_RULES_SQL(param);
            string Lv_sRESULT = EXECSQL_WEB(new string[] { Lv_sSQL });
            return Lv_sRESULT;
        }
        public string Pbc_INSERT_FILTER_RULES_SQL(input_Param param)
        {
            string Lv_sSQL = $@"INSERT INTO APIM.APIM_USER_API_FILTER_RULES
                                (PERM_ID, RULE_GROUP, PARAM_KEY, PARAM_VALUE, CREATION_DATE, CREATED_BY, LAST_UPDATE_DATE, LAST_UPDATED_BY)
                                VALUES('{param.PERM_ID}', 
                                       '{param.RULE_GROUP}',
                                       '{param.PARAM_KEY}',
                                       '{param.PARAM_VALUE}',
                                       SYSDATE(),
                                       '{param.LAST_UPDATED_BY}',
                                       SYSDATE(),
                                       '{param.LAST_UPDATED_BY}')";
            return Lv_sSQL;
        }

        /// <summary>
        /// 【修改內部WEBAPI參數多階層白名單明細表資料】
        /// </summary>
        /// <returns></returns>
        public string Pbc_UPDATE_FILTER_RULES(input_Param param)
        {
            //先進行參數檢核
            if (string.IsNullOrEmpty(param.RULE_ID))
            {
                throw new Exception("規則編號不可為空值，請重新確認！");
            }
            if (string.IsNullOrEmpty(param.PERM_ID))
            {
                throw new Exception("關聯主表不可為空值，請重新確認！");
            }
            if (string.IsNullOrEmpty(param.RULE_GROUP))
            {
                throw new Exception("條件群組編號不可為空值，請重新確認！");
            }
            if (string.IsNullOrEmpty(param.PARAM_KEY))
            {
                throw new Exception("WebAPI參數名稱不可為空值，請重新確認！");
            }
            if (string.IsNullOrEmpty(param.PARAM_VALUE))
            {
                throw new Exception("允許的參數值不可為空值，請重新確認！");
            }

            //開始修改資料
            string Lv_sSQL = Pbc_UPDATE_FILTER_RULES_SQL(param);
            string Lv_sRESULT = EXECSQL_WEB(new string[] { Lv_sSQL });
            return Lv_sRESULT;
        }
        public string Pbc_UPDATE_FILTER_RULES_SQL(input_Param param)
        {
            string Lv_sSQL = $@"UPDATE APIM.APIM_USER_API_FILTER_RULES
                                   SET RULE_GROUP = '{param.RULE_GROUP}',
                                       PARAM_KEY = '{param.PARAM_KEY}',
                                       PARAM_VALUE = '{param.PARAM_VALUE}',
                                       LAST_UPDATE_DATE = SYSDATE(),
                                       LAST_UPDATED_BY = '{param.LAST_UPDATED_BY}'
                                 WHERE RULE_ID = '{param.RULE_ID}'
                                   AND PERM_ID = '{param.PERM_ID}'";
            return Lv_sSQL;
        }

        /// <summary>
        /// 【刪除內部WEBAPI參數多階層白名單明細表資料】
        /// </summary>
        /// <returns></returns>
        public string Pbc_DELETE_FILTER_RULES(input_Param param)
        {
            //先進行參數檢核
            if (string.IsNullOrEmpty(param.RULE_ID))
            {
                throw new Exception("規則編號不可為空值，請重新確認！");
            }
            if (string.IsNullOrEmpty(param.PERM_ID))
            {
                throw new Exception("關聯主表不可為空值，請重新確認！");
            }
            if (string.IsNullOrEmpty(param.RULE_GROUP))
            {
                throw new Exception("條件群組編號不可為空值，請重新確認！");
            }
            if (string.IsNullOrEmpty(param.PARAM_KEY))
            {
                throw new Exception("WebAPI參數名稱不可為空值，請重新確認！");
            }
            if (string.IsNullOrEmpty(param.PARAM_VALUE))
            {
                throw new Exception("允許的參數值不可為空值，請重新確認！");
            }

            //開始刪除資料
            string Lv_sSQL = Pbc_DELETE_FILTER_RULES_SQL(param);
            string Lv_sRESULT = EXECSQL_WEB(new string[] { Lv_sSQL });
            return Lv_sRESULT;
        }
        public string Pbc_DELETE_FILTER_RULES_SQL(input_Param param)
        {
            string Lv_sSQL = $@"DELETE FROM APIM.APIM_USER_API_FILTER_RULES
                                 WHERE RULE_ID = '{param.RULE_ID}'
                                   AND PERM_ID = '{param.PERM_ID}'
                                   AND RULE_GROUP = '{param.RULE_GROUP}'
                                   AND PARAM_KEY = '{param.PARAM_KEY}'
                                   AND PARAM_VALUE = '{param.PARAM_VALUE}'";
            return Lv_sSQL;
        }
        #endregion

        #region 操作紀錄
        /// <summary>
        /// 【取得操作紀錄資料】
        /// </summary>
        /// <returns></returns>
        public output_Param Pbc_GET_CALL_LOGS_DATA(input_Param param)
        {
            output_Param Lv_sRESULT = new output_Param();

            //初始SQL
            Lv_sRESULT.SQL = Pbc_GET_CALL_LOGS_DATA_SQL(param);

            //開始取得資料並回傳
            Lv_sRESULT.DATA = GetData_MySQL(GetFinalSQL_MySQL(param.PAGEINDEX, param.ROWNUM, Lv_sRESULT.SQL));

            return Lv_sRESULT;
        }
        public string Pbc_GET_CALL_LOGS_DATA_SQL(input_Param param)
        {
            string Lv_sSQL = $@"SELECT A.CREATION_DATE,
                                       CONCAT(A.USER_ID, ' (', B.NAME, ')') AS CREATED_BY,
                                       A.API_CODE,
                                       A.USER_PROMPT,
                                       A.HTTP_STATUS,
                                       A.EXECUTION_TIME_MS,
                                       A.CLIENT_IP,
                                       A.TRACE_ID,
                                       A.PROVIDERS_KEY_ID,
                                       A.REQUEST_PAYLOAD,
                                       A.RESPONSE_SUMMARY
                                  FROM APIM.APIM_API_CALL_LOGS A
                                  LEFT JOIN CENTRAL_SJ.PS_EMPLOYEE_ALL B
                                    ON A.USER_ID = B.EMPNO
                                   AND B.ORG_ID = {Gv_sORG_ID}";

            //若日期有傳入值，則納入搜尋條件
            if (!string.IsNullOrEmpty(param.START_DATE) && !string.IsNullOrEmpty(param.END_DATE))
            {
                if (param.START_DATE.Contains(" ") || param.END_DATE.Contains(" "))
                {
                    Lv_sSQL += " WHERE A.CREATION_DATE BETWEEN STR_TO_DATE('" + param.START_DATE + "','%Y-%m-%d %H%i') AND STR_TO_DATE('" + param.END_DATE + "','%Y-%m-%d %H%i') ";
                }
                else
                {
                    Lv_sSQL += " WHERE A.CREATION_DATE >= STR_TO_DATE('" + param.START_DATE + "','%Y-%m-%d') AND A.CREATION_DATE < STR_TO_DATE(DATE_FORMAT(DATE_ADD(str_to_date('" + param.END_DATE + "', '%Y-%m-%d'),INTERVAL 1 DAY),'%Y-%m-%d'),'%Y-%m-%d') ";
                }
            }

            Lv_sSQL += (string.IsNullOrEmpty(param.USER_ID) ? "" : $" AND A.USER_ID = '{param.USER_ID}' ") +
                       (string.IsNullOrEmpty(param.API_CODE) ? "" : $" AND A.API_CODE = '{param.API_CODE}'") +
                       (string.IsNullOrEmpty(param.IS_BLOCKED) ? "" : $" AND A.IS_BLOCKED = '{param.IS_BLOCKED}'") +
                       (string.IsNullOrEmpty(param.TRACE_ID) ? "" : $" AND A.TRACE_ID = '{param.TRACE_ID}'");

            return Lv_sSQL;
        }
        #endregion

        #region 緊急總開關 (系統全域設定)
        /// <summary>
        /// 【取得緊急總開關資料】
        /// </summary>
        /// <returns></returns>
        public output_Param Pbc_GET_SYSTEM_CONFIG_DATA(input_Param param)
        {
            output_Param Lv_sRESULT = new output_Param();

            //初始SQL
            Lv_sRESULT.SQL = Pbc_GET_SYSTEM_CONFIG_DATA_SQL(param);

            //開始取得資料並回傳
            Lv_sRESULT.DATA = GetData_MySQL(GetFinalSQL_MySQL(param.PAGEINDEX, param.ROWNUM, Lv_sRESULT.SQL));

            return Lv_sRESULT;
        }
        public string Pbc_GET_SYSTEM_CONFIG_DATA_SQL(input_Param param)
        {
            string Lv_sSQL = $@"SELECT A.CONFIG_KEY,
                                       A.CONFIG_VALUE,
                                       A.VALUE_TYPE,
                                       A.CONFIG_GROUP,
                                       A.DESCRIPTION,
                                       A.IS_EDITABLE,
                                       A.LAST_UPDATE_DATE,
                                       CONCAT(A.LAST_UPDATED_BY, ' (', B.NAME, ')') AS LAST_UPDATED_BY
                                  FROM APIM.APIM_SYSTEM_CONFIG A
                                  LEFT JOIN CENTRAL_SJ.PS_EMPLOYEE_ALL B
                                    ON A.LAST_UPDATED_BY = B.EMPNO
                                   AND B.ORG_ID = {Gv_sORG_ID}";

            Lv_sSQL += (string.IsNullOrEmpty(param.CONFIG_GROUP) ? "" : $" WHERE CONFIG_GROUP = '{param.CONFIG_GROUP}' ");

            return Lv_sSQL;
        }

        /// <summary>
        /// 【修改緊急總開關資料】
        /// </summary>
        /// <returns></returns>
        public string Pbc_UPDATE_SYSTEM_CONFIG(input_Param param)
        {
            //先進行參數檢核
            if (string.IsNullOrEmpty(param.GATEWAY_ENABLED))
            {
                throw new Exception("開關參數不可為空值，請重新確認！");
            }

            //開始修改資料
            string Lv_sSQL = Pbc_UPDATE_SYSTEM_CONFIG_SQL(param);
            string Lv_sRESULT = EXECSQL_WEB(new string[] { Lv_sSQL });
            return Lv_sRESULT;
        }
        public string Pbc_UPDATE_SYSTEM_CONFIG_SQL(input_Param param)
        {
            string Lv_sSQL = $@"UPDATE APIM.APIM_SYSTEM_CONFIG
                                   SET CONFIG_VALUE = CASE 
                                                         WHEN CONFIG_KEY = 'AI_GATEWAY_ENABLED' THEN '{param.GATEWAY_ENABLED}'
                                                         WHEN CONFIG_KEY = 'GATEWAY_MAINTENANCE_MSG' THEN '{param.GATEWAY_MSG}'
                                                      END,
                                       LAST_UPDATE_DATE = SYSDATE(),
                                       LAST_UPDATED_BY = '{param.LAST_UPDATED_BY}'
                                 WHERE CONFIG_KEY IN ('AI_GATEWAY_ENABLED', 'GATEWAY_MAINTENANCE_MSG')";
            return Lv_sSQL;
        }
        #endregion

        #region 參數
        /// <summary>
        /// 【傳入的資料結構】
        /// </summary>
        public class input_Param
        {
            public int PAGEINDEX { get; set; } = 1;             //頁碼
            public int ROWNUM { get; set; } = 0;                //每頁數量
            public string EMPNO { get; set; } = "";             //帳號 (員工工號)
            public string PWD { get; set; } = "";               //ERP密碼
            public string LOGIN_FM { get; set; } = "";          //是否為網頁登入
            public string PROVIDER_CODE { get; set; } = "";     //廠商代碼
            public string PROVIDER_NAME { get; set; } = "";     //廠商名稱
            public string CONTACT_EMAIL { get; set; } = "";     //廠商聯絡信箱
            public string STATUS { get; set; } = "";            //狀態
            public int RATE_LIMIT_PER_MIN { get; set; } = 60;   //廠商金鑰每分鐘限制次數
            public string KEY_ID { get; set; } = "";            //廠商金鑰編號
            public string KEY_NAME { get; set; } = "";          //廠商金鑰名稱
            public string LAST_UPDATED_BY { get; set; } = "";   //最後修改人員
            public string? API_CODE { get; set; } = "";         //對外統一API代號
            public string API_NAME { get; set; } = "";          //API中文名稱
            public string TARGET_URL { get; set; } = "";        //公司內部實際完整WebAPI網址
            public string HTTP_METHOD { get; set; } = "";       //請求方法 (GET, POST)
            public string PERM_ID { get; set; } = "";           //關聯主表 APIM_USER_API_PERMISSIONS.PERM_ID
            public string RULE_ID { get; set; } = "";           //規則流水號 APIM_USER_API_FILTER_RULES.RULE_ID
            public string RULE_GROUP { get; set; } = "";        //條件群組編號 (同組內為AND交集，不同組之間為OR聯集)
            public string PARAM_KEY { get; set; } = "";         //WebAPI參數名稱 (如: PLANT_CODE, LINE_ID, SFCS_MODEL)
            public string PARAM_VALUE { get; set; } = "";       //允許的參數值 (如: A, 001, SM01)
            public string? USER_ID { get; set; } = "";          //實際發問的員工工號或帳號 (由MCP平台傳入)
            public string? IS_BLOCKED { get; set; } = "";       //是否被APIM規則阻擋 (0:放行, 1:被權限或過濾規則攔截)
            public string? TRACE_ID { get; set; } = "";         //追蹤碼 (UUID，串聯同一次對話中AI連續呼叫多支API的軌跡)
            public string? START_DATE { get; set; } = "";       //開始日期
            public string? END_DATE { get; set; } = "";         //結束日期
            public string? SOURCE { get; set; }                 //登入時的來源 (agent:AI Agent, admin:內部後台)
            public string? CONFIG_GROUP { get; set; } = "";     //緊急總開關的群組 (系統全域設定)
            public string? GATEWAY_ENABLED { get; set; } = "";  //緊急總開關的啟用否 (系統全域設定)
            public string? GATEWAY_MSG { get; set; } = "";      //緊急總開關的停用訊息 (系統全域設定)
        }

        /// <summary>
        /// 【接收傳入的TOKEN】
        /// </summary>
        public class TokenRequest
        {
            public string Token { get; set; } = "";
        }

        //////////////////////////////////////////////////////////////////

        /// <summary>
        /// 【傳出的資料結構】
        /// </summary>
        public class output_Param
        {
            public DataTable DATA { get; set; } = new DataTable();
            public int TOTALCOUNT { get; set; } = 0;
            public string SQL { get; set; } = "";
        }
        #endregion
    }
}
