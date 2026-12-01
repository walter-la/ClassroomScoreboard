# 課堂分組記分板

**一邊放簡報，一邊替各組加分。** 這是給老師上課、分組競賽和課堂遊戲用的 Windows 記分板。半透明視窗可置頂疊在 PowerPoint 或瀏覽器前方，讓學生看清楚組名、分數和加扣分提示。

**[下載 ClassroomScoreboard.exe](https://github.com/walter-la/ClassroomScoreboard/releases/download/v1.0.2/ClassroomScoreboard.exe)** · [查看 v1.0.2 發布頁面](https://github.com/walter-la/ClassroomScoreboard/releases/tag/v1.0.2)

Windows x64 單檔，下載後直接開啟，免安裝、可離線使用。這次更新把淡藍色分數移到組名右側並對齊，視窗也會隨顯示的計分按鈕縮窄或加寬，投影時可留更多空間給教材。

已在 Windows 11 驗證。Windows 10、教室外接投影及 PowerPoint 簡報者模式仍待實機驗證。

![v1.0.2 記分板實際畫面，六組以不同顏色辨識，淡藍色分數與快捷計分按鈕排在組名右側。](docs/images/readme/scoreboard.png)

上圖及下方的操作紀錄、設定皆為 v1.0.2 實機畫面，使用示範資料。

## 上課怎麼用

1. **開啟就能計分。** 預設六組，按「新增組別」或「減少組別」調整數量。點鉛筆修改組名，按 Enter 確認，按 Esc 取消。
2. **投影時邊講邊記分。** 拖曳標題列把視窗放到投影片一角，確認標題列顯示「置頂中」。預設顯示 +1、+5、+10 和 −1。到「設定 → 快捷計分按鈕」勾選上課要用的按鈕，也可設定自訂加分與扣分。
3. **按錯可以還原，結算可直接放大。** 點「還原上一步」逐筆撤銷。活動結束按最大化放大組名與分數。點「重設分數」可全部歸零，保留組名與操作紀錄。
4. **下一堂課可以接著用。** 分數、組名及可還原的步驟會自動儲存。到「操作紀錄」可查詢某組的得分過程或匯出 CSV。到「設定」可調整透明度、快捷分值、動畫及音量。

### 操作紀錄

可依操作或組別篩選，查看每次變動前後的分數，並將目前的結果匯出為 CSV。

![v1.0.2 操作紀錄實際畫面，顯示火箭隊加分、獅子隊扣分，以及星光隊的還原紀錄。](docs/images/readme/history.png)

### 設定

勾選上課需要的快捷按鈕，也能調整視窗透明度、加扣分動畫與音量。

![v1.0.2 設定實際畫面，顯示快捷按鈕勾選、自訂加扣分分值、置頂、透明度、動畫和音效。](docs/images/readme/settings.png)

右下角會顯示儲存狀態。若出現「尚未儲存」，請查看提示並按「重試儲存」。資料保存在這台電腦的 `%LOCALAPPDATA%\ClassroomScoreboard`。

## 開發與驗證

使用 C#、WPF 和 .NET 10 SDK。從專案根目錄執行 `./scripts/build.ps1`、`./scripts/test.ps1` 或 `./scripts/publish.ps1`。詳見[建置及發布](docs/BUILD_AND_RELEASE.md)、[v1.0.2 驗證紀錄（含 SHA-256）](docs/PROJECT_STATUS.md)和[初版驗證報告](docs/VERIFICATION.md)。
