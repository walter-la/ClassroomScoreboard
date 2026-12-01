# 0.1.0-preview.1 驗證報告

測試日期為 2026-12-01。Windows 11 Pro 26H2 x64，組建 26300，.NET SDK 10.0.404，單螢幕 3440 × 1440，DPI 96（100%）。PowerPoint 16.0.20625.20142，Chrome 158.0.8127.38。

| 交付資訊 | 值 |
|---|---|
| 發布檔案 | `artifacts/publish/ClassroomScoreboard.exe` |
| 發布配置 | Release，win-x64，self-contained single-file |
| 大小 | 140,108,161 bytes |
| SHA-256 | `1360DC6FC2FFB8C62745BF3BF36352E9CDB4B76730FBA541797D42C44F0C52B1` |
| 對應程式碼 Git commit | `1d516f2cb095146b2c38f646e413ac99d7890d7d` |

## 已驗證

| 項目 | 結果及實測範圍 |
|---|---|
| Release 與發布 | PASS。建置零警告、零錯誤，發布資料夾只有 EXE。直接執行並確認封裝的 `wpfgfx_cor3.dll` 從 EXE 解壓目錄載入。瀏覽器測試工作階段沒有提升成系統管理員。 |
| 核心與整合 | PASS。xUnit 9 項全數通過。驗證六組零分、有號分數及溢位、100 次逐筆計分、六種 Undo、設定與 Undo 隔離、無異動重設、快速保存、備份復原、損毀及新版資料保留、寫入錯誤和 CSV 的 BOM／引號／公式保護。 |
| WPF 桌面 | PASS。FlaUI 對上述雜湊的 EXE 操作，驗證獨立 Tabs、一／六／九組、置頂切換、滑鼠實際拖曳及拖邊調整、最大化等比放大及還原、Enter／Esc、100 次逐筆加分、加扣分、重設、Undo、設定即時套用、關閉後重啟、終止後恢復已成功保存的分數，以及重複啟動喚醒。 |
| 視覺 | PASS。本機實際截圖檢查標題、組名與分數對比、半透明背景、捲動、三頁及綠色／紅色動效。 |
| PowerPoint | PASS。獨立測試簡報在編輯與單螢幕全螢幕放映期間，以 Win32 核對記分板視窗排序在 PowerPoint 視窗上方。 |
| 一般視窗與瀏覽器 | PASS。同機一般測試視窗作為半透明背景。Chrome 使用獨立設定檔及本機課堂頁面，測到記分板維持在瀏覽器之上。 |

## 尚未驗證

| 狀態 | 項目 |
|---|---|
| BLOCKED | Windows 10 實機、沒有 .NET Desktop Runtime 的乾淨 Windows 裝置、教室外接投影和雙螢幕（含拔除後重新定位）。 |
| BLOCKED | PowerPoint 簡報者模式。嘗試本機單螢幕快捷鍵路徑，測試簡報的標題列／前景焦點未能可靠取得，未確認進入 Presenter View。雙螢幕 Presenter View 仍需設備。 |
| NOT RUN | 實機 720p／1080p／4K、DPI 125%／150% 及混合 DPI。現有螢幕實測 3440 × 1440 與 100%。 |
| NOT RUN | 實際聽測不同音色、音量與關閉音效、用 Excel 開啟 CSV、實體斷網與校方執行政策。已驗證本機頁面及音量／開關保存。 |
| NOT RUN | 磁碟實體滿載、斷電，或長期累積大量歷史的效能。自動測試涵蓋元件級 I/O 錯誤和程序強制終止。 |

Microsoft 的 .NET 10 Windows 支援表列 Windows 10 21H2、1809、1607 LTSC／Enterprise，支援仍取決於特定版別的生命週期。此報告不把 Windows 10 22H2 一般版的 ESU 等同於 .NET 10 官方支援。正式版本標籤待必要實機項目通過。[Microsoft .NET 10 支援表](https://learn.microsoft.com/en-us/dotnet/core/install/windows)

## 截圖與原始結果

- [記分板](images/verification/01-scoreboard.png)、[最大化](images/verification/02-maximized.png)、[九組](images/verification/03-many-teams.png)、[單組](images/verification/04-one-team.png)
- [操作紀錄](images/verification/05-history.png)、[設定](images/verification/06-settings.png)、[加分效果](images/verification/07-add-feedback.png)、[扣分效果](images/verification/08-deduct-feedback.png)
- 本機 `artifacts/test-results/core.trx`、`artifacts/test-results/build.txt`、`artifacts/test-results/verification.txt`、`artifacts/powerpoint-test.txt` 及 `artifacts/browser-test.txt`。
