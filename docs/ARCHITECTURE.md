# 架構

- `ClassroomScoreboard.Core` 以 net10.0 提供不可變狀態、命令執行、事件與 Undo。每個命令計算新狀態和受影響組別。Undo 套用原操作前的組別陣列，並追加獨立事件。歷史 CSV 可獨立於 WPF 測試。
- `StateStore` 讀取、驗證及原子保存 System.Text.Json 快照。`SaveQueue` 在單一背景寫入者上合併待處理的快照。ViewModel 顯示最後保存結果，關窗會等待最新保存。
- `ClassroomScoreboard` 以 WPF/XAML 及 CommunityToolkit.Mvvm 綁定三頁、指令與設定。唯讀隊伍 ViewModel 只反映領域狀態。滑鼠、鍵盤、渲染和音效由 View 接應。
- 自訂標題列保留 WPF WindowChrome 與原生調整大小區域。Win32 工作區計算用於最大化、監視器變動後的視窗復原。應用程式宣告 Per-Monitor V2 DPI。
- 同一 Windows 工作階段使用命名 Mutex 和喚醒事件；由跨工作階段 Mutex 避免相同資料路徑的競爭寫入。
- `ClassroomScoreboard.Tests` 測核心、保存與 CSV。FlaUI 測試從發布檔啟動 WPF 並使用獨立資料目錄。
