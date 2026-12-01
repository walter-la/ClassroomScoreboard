# 建置及發布

建置使用 .NET 10 SDK，測試依賴由 NuGet 還原。可用 Microsoft ZIP 在專案 .dotnet 解壓安裝，免系統級變更。執行 scripts/build.ps1、scripts/test.ps1、scripts/publish.ps1。Release 使用 win-x64、自包含、單檔、嵌入原生庫、不修剪。artifacts/publish 交付 EXE，公布大小、SHA-256、版本及 commit。獨立機測通過後再打正式版本標籤。未簽章及校方執行政策依環境記錄。
