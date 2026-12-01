# 設計決策

- 確認使用 WPF、.NET 10、Toolkit MVVM、System.Text.Json、xUnit、win-x64 單檔自包含。測試優先評估 FlaUI。
- 允許負分，總分使用有號 Int32 與 checked 算術。快捷取 1–9999；名稱最多 32 個 UTF-16 單位，長名稱以省略顯示。
- 快照與追加歷史置於單一原子提交，避免異常中止造成三份資料不一致。容量隨歷史及 Undo 增長，保留完整紀錄。
- Microsoft 支援表列 Windows 10 21H2、1809、1607 LTSC／Enterprise，須依版本生命週期核對。一般 22H2 的 ESU 與 .NET 支援表分別判讀。Windows 10 仍需實機驗證。[Windows 支援表](https://learn.microsoft.com/en-us/dotnet/core/install/windows)
