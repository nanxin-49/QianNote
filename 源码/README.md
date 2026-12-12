# 随手记源码

[下载与使用](../README.md) · [第三方许可](THIRD-PARTY.txt)

在仓库根目录运行 `.\源码\build.ps1` 构建应用及便携包。运行 `.\源码\build.ps1 -Test` 在独立临时目录中测试。

| 文件 | 职责 |
| --- | --- |
| [Program.cs](src/Program.cs) | 程序入口、单实例唤起、加载嵌入的编辑器 |
| [Note.xaml](src/Note.xaml) 和 [NoteWindow.cs](src/NoteWindow.cs) | 悬浮入口、草稿编辑、历史搜索和阅读 |
| [Notebook.cs](src/Notebook.cs) | UTF-8 草稿写入、归档与读取 |
| [Markdown.cs](src/Markdown.cs) | 按光标所在行切换原文与排版 |
| [Appearance.cs](src/Appearance.cs) 和 [Position.cs](src/Position.cs) | 主题、透明度、窗口位置和偏好恢复 |
| [Tests.cs](tests/Tests.cs) | 桌面窗口和文件读写测试 |

构建脚本将 `vendor/ICSharpCode.AvalonEdit.dll`、XAML 和许可文件嵌入程序。更换编辑器版本时，请核对来源及许可，并更新 [构建脚本](build.ps1) 中的哈希校验。
