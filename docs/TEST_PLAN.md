# 測試計畫

| 驗收 | 測試方式 |
|---|---|
| A1 | xUnit 驗證預設、限制、名稱、負分、重設、100 次操作和溢位；FlaUI 對實測按鈕連按 100 次並核對磁碟事件。 |
| A2 | xUnit 逐筆還原六種操作及驗證設定不影響 Undo；FlaUI 驗證重啟還原。 |
| A3 | xUnit 用獨立目錄測原子保存佇列、備份、損毀與較新版 Schema、寫入錯誤；FlaUI 測正常開關、強制終止和第二份 EXE 喚醒。 |
| A4 | 視覺檢查與 FlaUI 拖曳、邊框調整、最大化、還原、縮放比例、單組及多組；加測不同工作區、DPI、外接顯示器與拔除後重開。 |
| A5 | 自動按加扣分、Undo、重設與獨立開關；檢查各組畫面回饋、使用教室設備聽測。 |
| A6 | xUnit 測 UTF-8 BOM、CSV 跳脫與 formula injection；FlaUI 測頁面切換及文字查詢；以 Excel 實際匯入抽樣。 |
| A7 | 查核發布目錄及 SHA-256。在無額外 Runtime、離線、非管理員環境執行；在 Windows 10／11、PowerPoint 編輯／放映／簡報者、瀏覽器與雙螢幕上查核。 |

執行命令見 [建置及發布](BUILD_AND_RELEASE.md)。環境、證據和結果見 [驗證報告](VERIFICATION.md)。受限於設備或權限的例項標 BLOCKED，其他待執行例項標 NOT RUN。
