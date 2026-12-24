namespace APIM_WEBAPI
{
    /// <summary>
    /// 全域設定檔讀取小幫手
    /// 用途：讓專案內任何類別都能直接讀取 appsettings.json 或 Docker 環境變數，無需層層傳遞 IConfiguration
    /// </summary>
    public static class AppConfigHelper
    {
        // 用來存放系統啟動時載入的設定物件
        private static IConfiguration? _configuration;

        /// <summary>
        /// 【初始化方法】（在 Program.cs 程式剛啟動時呼叫一次即可）
        /// </summary>
        public static void Initialize(IConfiguration configuration)
        {
            _configuration = configuration;
        }

        /// <summary>
        /// 【取得 SFCS_BASE_API 網址】
        /// 運作邏輯：
        /// 1. 優先讀取外部環境變數（例如 docker-compose.yml 裡的 BaseApiUrls__SfcsBaseApi）
        /// 2. 若無外部環境變數，則自動讀取 appsettings.json 裡的 BaseApiUrls:SfcsBaseApi
        /// 3. 若兩者都沒設定，則使用後方 ?? 提供的預設測試區網址
        /// </summary>
        public static string SFCSBASEAPI =>
            _configuration?["BaseApiUrls:SFCSBASEAPI"] ?? "http://10.1.1.84/SFCS_BASE_API/";

        /// <summary>
        /// 【取得 MES_BASE_API 網址】（運作邏輯同上）
        /// </summary>
        public static string MESBASEAPI =>
            _configuration?["BaseApiUrls:MESBASEAPI"] ?? "http://10.1.1.49/MES_BASE_API_JY/";
    }
}
