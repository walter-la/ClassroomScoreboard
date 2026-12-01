# 建置及發布

## 開發環境

Windows x64、.NET 10 SDK、PowerShell 及 Git。初次還原使用 NuGet。這次使用 Microsoft x64 SDK ZIP 10.0.404 與官方 SHA-512 驗證後解壓到專案 `.dotnet`。腳本優先使用該目錄的 `dotnet.exe`。系統已裝對應 SDK 時可直接使用。Python 與 Pillow 只用於重新生成已提交的媒體資源。

```powershell
./scripts/build.ps1
./scripts/test.ps1
./scripts/publish.ps1
./scripts/test.ps1 -Ui
./scripts/powerpoint-test.ps1
./scripts/browser-test.ps1
```

xUnit 產生 TRX。FlaUI 及前景瀏覽器、PowerPoint 測試需可收到桌面輸入的互動式工作階段。PowerPoint 使用新建空白測試簡報，若已有 PowerPoint 執行個體，腳本會先停止。瀏覽器腳本使用專屬測試設定檔與本機頁面。測試和發布產物都留在 `artifacts/`，其內容不進 Git。

## 使用端

Release 發布採用 `net10.0-windows`、`win-x64`、自包含、原生元件封裝、單檔及停止修剪，輸出 `artifacts/publish/ClassroomScoreboard.exe`。發布腳本驗證整個交付資料夾只包含此 EXE，並輸出大小與 SHA-256。部分原生 DLL 由 .NET Bundle 在執行時解壓，資料仍寫至使用者的本機資料目錄。

EXE 未簽章。若學校裝置顯示 SmartScreen 或應用程式控管通知，由管理端依現行政策處理。驗證 Windows 10 目標版、乾淨環境與教室投影後，再建立正式版本標籤。
