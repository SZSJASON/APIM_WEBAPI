# APIM_WEBAPI

以 **.NET 10** 建置的 ASP.NET Core Web API 專案。本文件整理專案用途、環境需求、啟動方式、測試方式與 Git 工作流程，協助開發者快速開始。

## 專案簡介

APIM_WEBAPI 是一個 ASP.NET Core Web API 專案，包含 API 控制器、共用資料模型及 Web Service 輔助程式。專案使用 Nullable Reference Types 與 Implicit Usings，並整合 JWT Bearer 驗證、OpenAPI、Scalar API 文件介面與 Docker 容器設定。

> 實際 API 路徑、資料來源及環境需求，請以程式碼與部署設定為準。請勿將正式環境密碼、金鑰或連線字串提交到版本控制。

## 技術與工具

- .NET 10 / ASP.NET Core Web API
- C# 與 Nullable Reference Types
- JWT Bearer 驗證
- OpenAPI 與 Scalar API 文件
- xUnit v3 單元測試
- Docker 容器化設定

## 專案結構

```text
.
├── .github/workflows/              # CI、master/develop 同步與 hotfix 分支清理
├── APIM_WEBAPI.slnx                 # Visual Studio solution
├── global.json                     # 指定 .NET 10 dotnet test 使用 MTP
├── APIM_WEBAPI/                     # Web API 主程式
│   ├── Controllers/                # API 控制器
│   ├── Models/                     # 資料模型
│   ├── Program.cs                  # 應用程式進入點與服務設定
│   ├── WSHELPER.cs                 # Web Service 共用輔助程式
│   └── APIM_WEBAPI.csproj           # 主專案設定
├── APIM_WEBAPI_TEST/                # xUnit 單元測試
└── README.md
```

## 開發環境需求

1. 安裝 .NET 10 SDK。使用 `dotnet --list-sdks` 確認 SDK 是否已安裝。
2. 使用支援 .NET 10 的 Visual Studio、Visual Studio Code 或 JetBrains Rider。
3. 若需建置容器版本，安裝 Docker Desktop 或 Docker Engine。
4. 還原 NuGet 套件時需要連線到 NuGet 套件來源。

## 快速開始

在 repository 根目錄開啟終端機：

```bash
dotnet restore APIM_WEBAPI.slnx
dotnet build APIM_WEBAPI.slnx
dotnet run --project APIM_WEBAPI/APIM_WEBAPI.csproj
```

啟動後，終端機會顯示本機 HTTP/HTTPS 位址。使用瀏覽器或 API 工具存取該位址的 API。若已啟用 Scalar 或 OpenAPI 文件頁，請依 `Program.cs` 中的路由設定開啟對應網址。

### 使用 Visual Studio

開啟 `APIM_WEBAPI.slnx`，將 `APIM_WEBAPI` 設為啟始專案後執行。啟動設定位於 `APIM_WEBAPI/Properties/launchSettings.json`（若有提供）。

## 設定與機密資料

一般應用程式設定放在 `APIM_WEBAPI/appsettings.json`，開發環境可使用 `appsettings.Development.json`。不同環境的網址、驗證設定與連線資訊，請透過環境變數、部署平台的 Secret 管理功能或 .NET User Secrets 注入。

本機開發可在主專案目錄執行：

```bash
dotnet user-secrets init --project APIM_WEBAPI/APIM_WEBAPI.csproj
dotnet user-secrets set "SomeSetting:Key" "本機開發值" --project APIM_WEBAPI/APIM_WEBAPI.csproj
```

請勿將正式密碼、Token、憑證私鑰或真實客戶資料放進 Git、README、Issue 或測試輸出。

## 單元測試

測試專案名稱為 `APIM_WEBAPI_TEST`，使用 xUnit v3。執行所有測試：

```bash
dotnet test APIM_WEBAPI.slnx
```

也可以只執行測試專案：

```bash
dotnet test APIM_WEBAPI_TEST/APIM_WEBAPI_TEST.csproj
```

目前包含基本冒煙測試，確認測試專案可以執行測試案例。後續可依需求加入控制器、服務與資料驗證測試。單元測試宜快速、可重複，並避免依賴正式資料庫或外部服務。

### `global.json` 的用途

repository 根目錄的 `global.json` 會告訴 .NET 10 的 `dotnet test` 使用 **Microsoft.Testing.Platform（MTP）**。本專案的 xUnit v3 測試採用 MTP；如果沒有這項設定，.NET 10 可能會用傳統 VSTest 模式執行，並因測試平台不相容而失敗。

這個檔案是測試工具設定，不是 API 的執行設定，也不會指定或安裝 .NET SDK 版本。CI 的 `actions/setup-dotnet` 負責準備 .NET 10 SDK。請保留 `global.json`；若日後更換測試框架或測試平台，再一併檢查此設定。

### 為什麼使用 `dotnet test`，不直接呼叫 `vstest.console.exe`？

`dotnet test` 是 .NET 專案常用的測試入口，能建置方案並呼叫專案設定的測試平台。本專案選用 MTP，因此由 `dotnet test` 搭配 `global.json` 執行。`vstest.console.exe` 是傳統 VSTest 的命令列工具，直接呼叫它會繞過目前選用的 MTP 測試模式，也不適合作為 Windows/Linux 共用的 CI 指令。

更多背景可參考 [.NET 官方測試文件](https://learn.microsoft.com/dotnet/core/testing/migrating-vstest-microsoft-testing-platform)。

## GitHub Actions 自動測試時機

CI workflow 檔案位於 `.github/workflows/ci.yml`，測試下列情況：

| 發生情況 | 會做什麼 |
| --- | --- |
| 推送到 `feature/*`、`hotfix/*` 或 `hotfix` 分支 | 還原套件、建置並執行單元測試 |
| 對 `master` 或 `develop` 開 PR、更新 PR 或重新開啟 PR | 測試 GitHub 暫存合併後的程式碼 |
| PR 合併到 `master` 或 `develop` | 不再重複執行一般 CI；`master` 合併後的整合測試由下方同步 workflow 負責 |

分支推送與 PR 都會測試，是為了在推送時及送審前各得到一次回饋。PR 合併後，內容已在合併前的 PR 檢查中測過；因此一般 CI 不會在 `master` 或 `develop` 的合併推送後再重跑一次。master→develop workflow 仍會在整合 master 與 develop 後執行測試，通過才自動更新 develop。

其他 Git Flow 自動化如下：

- `.github/workflows/gitflow-sync-master-to-develop.yml`：master 有新提交時，先嘗試自動合併回 develop；合併乾淨會先測試再推送，發生衝突或推送失敗才建立同步 PR。
- `.github/workflows/gitflow-delete-merged-hotfix.yml`：`hotfix` 或 `hotfix/*` PR 合併到 master 後，刪除同一 repository 中已完成的 hotfix 來源分支。手動關閉 PR 不會刪除分支。
- CI 使用自架 Runner 的 `self-hosted` 與自訂 `dotnet10` 標籤，不綁定 Windows 或 Linux。所有可執行這些工作流程的 Windows/Linux Runner 都要有 `dotnet10` 標籤；未來若希望每次都在兩種系統各測一次，需再設定 Runner 矩陣。

這些 workflow 是 CI 與 Git Flow 自動化，尚未設定 CD 部署流程。

## Docker

專案包含 `APIM_WEBAPI/Dockerfile`。可在 repository 根目錄建置映像：

```bash
docker build -f APIM_WEBAPI/Dockerfile -t APIM-webapi .
```

啟動容器時，請依 Dockerfile 與部署環境需求設定連接埠、環境變數及機密資料。正式環境建議使用受管理的容器 Registry 與 Secret 設定。

## Git 分支與提交習慣

本 repository 使用簡化的 Git Flow：

- `master`：穩定且可部署的版本。
- `develop`：日常整合與下一版本的開發分支。
- `feature/<名稱>`：由 `develop` 切出功能分支，完成後合併回 `develop`。
- `hotfix/<名稱>`：由 `master` 切出緊急修正，完成後合併回 `master`，並同步回 `develop`。建議保留斜線和修正名稱，方便辨認及同時處理多個 hotfix。
- `hotfix`：目前 CI 也接受這個沒有斜線的舊式分支名稱；新分支仍建議使用 `hotfix/<名稱>`。

一般功能請先更新 `develop` 再建立分支：

```bash
git switch develop
git pull --ff-only
git switch -c feature/功能名稱
```

提交訊息建議使用清楚、簡短的動詞描述，例如 `feat: 新增查詢 API`、`fix: 修正驗證錯誤`、`docs: 更新部署說明`。PR 標題請使用清楚的繁體中文；repository 已設定 merge commit 標題使用 PR 標題、內文使用 PR 說明。GitHub 合併時就會以 PR 標題做為提交標題，讓歷史紀錄容易閱讀。這個設定只影響之後的 merge commit，不會改寫舊提交。

## 常用命令

```bash
dotnet restore APIM_WEBAPI.slnx       # 還原套件
dotnet build APIM_WEBAPI.slnx         # 建置方案
dotnet test APIM_WEBAPI.slnx          # 執行測試
dotnet clean APIM_WEBAPI.slnx         # 清除建置輸出
dotnet format APIM_WEBAPI.slnx        # 整理程式碼格式
```

## 疑難排解

- **找不到 .NET SDK**：確認已安裝 .NET 10 SDK，再執行 `dotnet --list-sdks`。
- **NuGet 還原失敗**：檢查網路與套件來源設定，再執行 `dotnet restore APIM_WEBAPI.slnx`。
- **本機連接埠被占用**：使用 `Properties/launchSettings.json` 或 `ASPNETCORE_URLS` 調整本機監聽位址。
- **測試未被探索**：確認 SDK 與測試套件已還原，再執行 `dotnet test APIM_WEBAPI.slnx`。
- **API 驗證失敗**：確認環境中的 JWT 設定完整，並確認呼叫端傳送正確的 Bearer Token。

## 貢獻流程

1. 從 `develop` 建立功能或修正分支。
2. 以小而清楚的提交完成變更，補上或更新對應測試與文件。
3. 在本機執行建置與測試，確認結果正常。
4. 推送分支並建立 Pull Request，說明變更原因、內容與驗證方式。
5. 經檢視與核准後合併至目標分支。

## 授權

目前 repository 未附授權條款檔案。若要對外散布或開放第三方使用，請由專案維護者確認並補上適用的 LICENSE。
