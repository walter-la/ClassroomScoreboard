# 專案進度

2026-12-01 已發布修正版 `v1.0.1`。`v1.0.0` 在連續還原已移除組別時，可能因 WPF 動畫早於列樣板套用而結束。已在舊版重現相同例外，修正版通過 20 次連續還原回歸測試、完整 FlaUI 測試及 9 項 xUnit 測試。GitHub 下載附件與本機 `artifacts/publish/ClassroomScoreboard.exe` 的 SHA-256 均為 `CA9508A319FA76D5A8BEA7713EDABA7C26176FBF56FB8353E4EF69A4BFEC9656`。建置來源為提交 `71d3374`。[GitHub 發布頁面](https://github.com/walter-la/ClassroomScoreboard/releases/tag/v1.0.1)

2026-12-01 交付 `0.1.0-preview.1`。功能來源與 EXE 對應到 `1d516f2cb095146b2c38f646e413ac99d7890d7d`。規格、UI 參考、原始碼、測試和 PowerShell 腳本均在本機 Git 的 `main`。

| 階段 | 狀態 |
|---|---|
| 0 環境、規格與技術驗證 | 完成。Windows 11 Pro 26H2 26300、.NET SDK 10.0.404。WPF 單檔、透明背景、尺寸縮放及置頂皆已以本機證據驗證。 |
| 1 核心計分 | 完成。組別、快捷、事件、完整快照 Undo、重設及溢位防護已有 xUnit 測試。 |
| 2 保存與復原 | 完成。原子保存、有序寫入、備份、損毀資料保留、持久化 Undo 與單一執行個體。 |
| 3 正式介面 | 完成。三頁、可拖曳縮放的浮動視窗、快捷設定、紀錄篩選與 CSV。 |
| 4 動畫及音效 | 完成實作。透過截圖驗證不同顏色與動態提示。實際喇叭聲音和音量差異待聽測。 |
| 5 驗證 | xUnit、FlaUI、PowerPoint 編輯模式和單螢幕全螢幕放映、Chrome 本機頁面通過。跨裝置與教室投影測試仍待執行。 |
| 6 發布 | 已建立及測試 Release win-x64 自包含單檔預覽版。正式標籤待必要相容性驗證。 |

[驗證報告](VERIFICATION.md)列出已驗證和未驗證的查核項目、執行環境、SHA-256 及實際截圖。
