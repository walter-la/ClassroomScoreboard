# 課堂分組記分板

可浮動置頂的 Windows 桌面記分板，適合搭配課堂投影、簡報或瀏覽器。

## 老師使用方式

1. 開啟 `ClassroomScoreboard.exe`。初次啟動會有六組，每組零分。拖曳淺色標題文字旁的區域可移動視窗。若需要將記分板留在簡報前方，確認標題列顯示「置頂中」。
2. 點每組右側的加扣分按鈕。用鉛筆編輯組名，按 Enter 確認或 Esc 取消。底部的增減組別按鈕會在最後新增或移除一組。
3. 點「還原上一步」可逐筆還原。點「重設分數」可全部歸零，組名與操作紀錄仍會保留。活動結束可最大化記分板放大分數。
4. 到「操作紀錄」依組別或類型查詢、搜尋並匯出目前篩選的 CSV。可直接用 Excel 開啟。
5. 到「設定」調整背景、快捷分值、動畫與音效。快捷分值按 Enter 或離開欄位即套用。資料會自動儲存，右下角顯示狀態。若顯示尚未儲存，請查看提示並使用「重試儲存」。

計分、歷史、設定及可還原的操作會保存在 `%LOCALAPPDATA%\ClassroomScoreboard`。發現損毀時請先保留主檔、備份和損毀副本。付給老師的發布資料夾只有 EXE，Windows 執行時會解壓必要原生元件並建立資料目錄。

## 開發與交付

目前交付版本為 `0.1.0-preview.1`，以 Windows 11 實測結果為準。Windows 10 與教室投影相容性請見 [驗證報告](docs/VERIFICATION.md)。

需 .NET 10 SDK。從專案根目錄執行 `./scripts/build.ps1`、`./scripts/test.ps1` 與 `./scripts/publish.ps1`。詳細命令和環境前提見 [建置及發布](docs/BUILD_AND_RELEASE.md)。[需求](docs/REQUIREMENTS.md)、[資料格式](docs/DATA_MODEL.md)、[專案進度](docs/PROJECT_STATUS.md) 是後續維護入口。
