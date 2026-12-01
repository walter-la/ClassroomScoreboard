# 資料模型

Schema 1。預設路徑為 %LOCALAPPDATA%\ClassroomScoreboard。state.json 為完整提交，包含日期、顯示／計分／回饋設定、螢幕範圍、穩定 GUID 的有序組別、操作歷史、Undo。組別陣列順序即顯示順序。事件含唯一 ID、序號、DateTimeOffset、類型、摘要、前後組別變化和 Undo 來源。Undo 儲存修改前完整組別快照。

同目錄獨立暫存寫入與 flush，再原子取代；state.backup.json 保有前次提交。主檔損毀時保留副本，並以有效備份復原。兩檔皆無法讀取時停止寫入，供人工處置。未知新版 Schema 停止載入及寫入。歷史在 JSON 內保持追加語意。另以 logs/application.log 保留保存錯誤等診斷。
