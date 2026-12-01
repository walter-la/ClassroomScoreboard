# 架構

獨立 net10.0 核心管理模型、操作、Undo、資料及匯出，供 xUnit 直接呼叫。net10.0-windows WPF 以 Toolkit 的 ObservableObject 和 RelayCommand 綁定。主視窗負責原生視窗及三頁，視圖專責動畫、輸入和音效。服務統一建立狀態修改和事件。儲存排程依序保存完整快照，關窗等待並允許錯誤重試。
