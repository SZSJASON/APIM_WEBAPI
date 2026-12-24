using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System.Data;
using System.Net.Http.Headers;
using System.Text;

namespace APIM_WEBAPI
{
    public class WSHELPER
    {
        /// <summary>
        /// 【用來刪除舊EXCEL檔案】
        /// </summary>
        public void DeleteOldData()
        {
            //判斷存放檔案的路徑資料夾是否存在，不存在則建立
            string Lv_Path = Path.GetTempPath();
            if (!Directory.Exists(Lv_Path)) { Directory.CreateDirectory(Lv_Path); }

            string[] files = Directory.GetFiles(Lv_Path);
            DateTime Lv_dLastDay = DateTime.Now.AddDays(-1);
            List<string> Lv_FileList = new List<string>();

            foreach (var file in files)
            {
                //要刪除前先判斷，如果檔案不存在，就跳過
                if (!File.Exists(file)) { continue; }

                //日期小於等於昨天的就刪除
                if (Convert.ToInt32(File.GetLastWriteTime(file).ToString("yyyyMMdd")) <= Convert.ToInt32(Lv_dLastDay.ToString("yyyyMMdd")) &&
                    (Path.GetExtension(file) == ".xls" || Path.GetExtension(file) == ".xlsx" || Path.GetExtension(file) == ".csv"))
                {
                    File.Delete(file);
                }
            }
        }

        /// <summary>
        /// 【執行SQL並取得資料】
        /// </summary>
        /// <param name="SQL"></param>
        /// <param name="TimeOut"></param>
        /// <returns></returns>
        public DataTable GetData_MySQL(string SQL)
        {
            // 1. 準備傳給資料庫 API 的參數
            Dictionary<string, object> Lv_Dic = new Dictionary<string, object>();
            Lv_Dic.Add("SFCS_MODEL", "CENTRAL");
            Lv_Dic.Add("SQL", SQL);

            // 2. 直接透過 AppConfigHelper 取得對應環境的 API 網址並呼叫
            //    - 本機按 F5 時，會自動抓到 appsettings.json 的測試區網址 (10.1.1.84)
            //    - 部署到 Docker 時，會自動抓到 docker-compose.yml 設定的網址
            string Lv_OutPut = getWebAPI_POST(Lv_Dic, AppConfigHelper.SFCSBASEAPI, "DBFUNC/API_GETSQLDATA_RC");

            // 3. 將回傳的 JSON 字串反序列化成 DataTable 回傳
            return JsonConvert.DeserializeObject<DataTable>(Lv_OutPut);
        }

        /// <summary>
        /// 【執行SQL並取得單筆資料】
        /// </summary>
        /// <param name="SFCS_MODEL"></param>
        /// <param name="SQL"></param>
        /// <returns></returns>
        public string GetSingleDATA_WEB_MySQL(string SQL)
        {
            // 1. 準備傳給資料庫 API 的參數
            Dictionary<string, object> Lv_Dic = new Dictionary<string, object>();
            Lv_Dic.Add("SFCS_MODEL", "CENTRAL");
            Lv_Dic.Add("SQL", SQL);

            // 2. 直接透過 AppConfigHelper 取得對應環境的 API 網址並呼叫
            //    - 本機按 F5 時，會自動抓到 appsettings.json 的測試區網址 (10.1.1.84)
            //    - 部署到 Docker 時，會自動抓到 docker-compose.yml 設定的網址
            string Lv_OutPut = getWebAPI_POST(Lv_Dic, AppConfigHelper.SFCSBASEAPI, "DBFUNC/API_GETSINGSQLDATA_RC");

            // 3. 將回傳的 JSON 字串反序列化成 STRING 回傳
            return JsonConvert.DeserializeObject<string>(Lv_OutPut);
        }

        /// <summary>
        /// 【執行SQL並取得大資料的CSV檔案路徑】
        /// </summary>
        /// <param name="SFCS_MODEL"></param>
        /// <param name="SQL"></param>
        /// <returns></returns>
        public string GetData_File_WEB_MySQL(string SQL)
        {
            // 1. 準備傳給資料庫 API 的參數
            Dictionary<string, object> Lv_Dic = new Dictionary<string, object>();
            Lv_Dic.Add("SFCS_MODEL", "CENTRAL");
            Lv_Dic.Add("SQL", SQL);

            // 2. 直接透過 AppConfigHelper 取得對應環境的 API 網址並呼叫
            //    - 本機按 F5 時，會自動抓到 appsettings.json 的測試區網址 (10.1.1.84)
            //    - 部署到 Docker 時，會自動抓到 docker-compose.yml 設定的網址
            string Lv_OutPut = getWebAPI_POST(Lv_Dic, AppConfigHelper.SFCSBASEAPI, "DBFUNC/API_GETSQLDATA_FILE_RC");

            // 3. 將回傳的 JSON 字串反序列化成 STRING 回傳
            return JsonConvert.DeserializeObject<string>(Lv_OutPut);
        }

        /// <summary>
        /// 【執行SQL並寫入資料】
        /// </summary>
        /// <param name="SFCS_MODEL"></param>
        /// <param name="SQL"></param>
        /// <returns></returns>
        public string EXECSQL_WEB(string[] SQL)
        {
            // 1. 準備傳給資料庫 API 的參數
            Dictionary<string, object> Lv_Dic = new Dictionary<string, object>();
            Lv_Dic.Add("SFCS_MODEL", "CENTRAL");
            Lv_Dic.Add("SQL", SQL);

            // 2. 直接透過 AppConfigHelper 取得對應環境的 API 網址並呼叫
            //    - 本機按 F5 時，會自動抓到 appsettings.json 的測試區網址 (10.1.1.84)
            //    - 部署到 Docker 時，會自動抓到 docker-compose.yml 設定的網址
            string Lv_OutPut = getWebAPI_POST(Lv_Dic, AppConfigHelper.SFCSBASEAPI, "DBFUNC/API_EXECSQL_RC");

            // 3. 將回傳的 JSON 字串反序列化成 STRING 回傳
            return JsonConvert.DeserializeObject<string>(Lv_OutPut);
        }

        /// <summary>
        /// 【POST-呼叫WebAPI取得資料】
        /// </summary>
        /// <param name="dic"></param>
        /// <param name="APIconn"></param>
        /// <param name="ControllerName"></param>
        /// <returns></returns>
        public string getWebAPI_POST(Dictionary<string, object> dic, string APIconn, string ControllerName)
        {
            // 組合參數資料，有異常時回傳
            string Lv_sParam = "【參數】";
            foreach (var ITEM in dic)
            {
                Lv_sParam += "\r\n" + ITEM.Key + " - " + ITEM.Value;
            }

            try
            {
                // HTTP取得資料
                HttpClient client = new HttpClient();
                client.BaseAddress = new Uri(APIconn);
                client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
                client.Timeout = TimeSpan.FromSeconds(1000);

                // 參數序列化
                var jsonText = JsonConvert.SerializeObject(dic);
                StringContent content = new StringContent(jsonText, Encoding.UTF8, "application/json");
                var response = client.PostAsync("api/" + ControllerName, content).Result;

                // callAPI過程中有問題就跳出並報錯
                if (response.IsSuccessStatusCode)
                {
                    return response.Content.ReadAsStringAsync().Result;
                }
                else
                {
                    string Lv_sError = JObject.Parse(response.Content.ReadAsStringAsync().Result).SelectToken("Message").ToString();
                    throw new ArgumentException(Lv_sError);
                }
            }
            catch (Exception ex)
            {
                throw new ArgumentException(ex.Message + "\r\n" + "\r\n" + Lv_sParam + "\r\n" + "\r\n" + "【ActionName】" + "\r\n" + ControllerName);
            }
        }

        /// <summary>
        /// 【將要查詢的SQL加上分頁查詢功能-輸出SQL】
        /// </summary>
        /// <param name="PAGEINDEX"></param>
        /// <param name="ROWNUM"></param>
        /// <param name="Lv_sSQL"></param>
        /// <returns></returns>
        public string GetFinalSQL_MySQL(int PAGEINDEX, int ROWNUM, string Lv_sSQL)
        {
            //20200903修改成 若ROWNUM為 -1 就回傳所有資料，不進行分頁查詢
            if (ROWNUM == -1)
            {
                return Lv_sSQL;
            }

            //PAGEINDEX與ROWNUM都是option param，若ROWNUM沒有填入就去config檔取值
            if (ROWNUM == 0)
            {
                ROWNUM = 20;
            }

            int Lv_RowIndex = (PAGEINDEX - 1) * ROWNUM;        //筆數(起)

            //組合取分頁的SQL
            string Lv_FinalSQL = Lv_sSQL + " LIMIT " + Lv_RowIndex + "," + ROWNUM;

            return Lv_FinalSQL;
        }

        /// <summary>
        /// 【取得登入資訊】
        /// </summary>
        /// <param name="SFCS_MODEL"></param>
        /// <param name="SQL"></param>
        /// <returns></returns>
        public string GetLOGIN_DATA(string ORG_ID, string EMPNO, string PWD, string LOGIN_FM)
        {
            // 1. 準備傳給資料庫 API 的參數
            Dictionary<string, object> Lv_Dic = new Dictionary<string, object>();
            Lv_Dic.Add("ORG_ID", ORG_ID);
            Lv_Dic.Add("EMPNO", EMPNO);
            Lv_Dic.Add("PWD", PWD);
            Lv_Dic.Add("LOGIN_FM", LOGIN_FM);

            // 2. 直接透過 AppConfigHelper 取得對應環境的 API 網址並呼叫
            //    - 本機按 F5 時，會自動抓到 appsettings.json 的測試區網址 (10.1.1.84)
            //    - 部署到 Docker 時，會自動抓到 docker-compose.yml 設定的網址
            //    - 這裡呼叫的是 MES_BASE_API 的 API，因為登入資訊是存放在 MESBASEAPI中
            string Lv_OutPut = getWebAPI_POST(Lv_Dic, AppConfigHelper.MESBASEAPI, "DBFUNC/API_SZS_WEB_CHK_PWD");

            // 3. 將回傳的 JSON 字串反序列化成 STRING 回傳
            return JsonConvert.DeserializeObject<string>(Lv_OutPut);
        }
    }
}
