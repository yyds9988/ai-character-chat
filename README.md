# AI 角色聊天（Windows 版）

一个纯本地的 Windows 桌面 AI 角色聊天软件：自己创建角色、写人设，接入任意 **OpenAI 兼容接口** 就能聊天。聊天记录只保存在本机，不经过任何第三方服务器（除了你自己填的模型接口）。

## 功能

- **多角色**：新建 / 编辑 / 删除角色，每个角色有独立的人设（系统提示词）、开场白、温度和可选的专用模型
- **自定义背景图**：每个角色可单独设置聊天背景图，气泡半透明压在背景上
- **独立聊天记录**：每个角色一份聊天记录，自动保存，重启不丢；可清空、可导出为 txt
- **导入 / 导出角色人格**：
  - 导入：JSON 角色卡（兼容常见角色卡字段 name/description/personality/scenario/first_mes）、PNG 角色卡（tEXt `chara`）、txt/md 人设文件（导入 PNG 卡时图片本身自动设为该角色背景图）
  - 导出：把角色导出为 JSON 分享给别人
- **语音接口**：
  - 朗读方式二选一：Windows 系统语音（免 key），或自定义 TTS 接口（OpenAI 兼容 `/audio/speech`）
  - 每个角色可单独设音色名和语速；可自动朗读回复，也可手动朗读上一条、随时停止
- **多角色语音派对**：勾选 2 个以上角色开派对——你说一句话，角色们轮流接话、互相搭话（自动续聊轮数 1–5 可调），每人用自己的音色朗读，轮到谁谁说话；可随时停止，可导出派对记录
- **接口通用**：设置里填接口地址、API Key、默认模型即可，兼容 OpenAI 格式的服务都能用（如硅基流动等）
- **内置示例**：首次启动自带「小助手」「故事伙伴」两个角色，开箱即试
- **免安装**：发布包自带 .NET 运行时，解压双击 `AiCharacterChat.exe` 就能用

## 使用方法

1. 解压发布包，双击 `AiCharacterChat.exe`
2. 点右上角「接口设置」，填接口地址、API Key 和默认模型名，保存
3. 左边选一个角色（或「＋ 新建角色」自创一个：起名字、写人设、写开场白）
4. 底部输入框打字，Enter 发送，Shift+Enter 换行

数据存放：`%AppData%\AiCharacterChat\data.json`（设置、角色、聊天记录都在这一个文件里，备份拷它即可）。

## 构建方法

需要 .NET 8 SDK：

```
dotnet publish -c Release -r win-x64 --self-contained false
```

免安装包是在框架依赖版输出的基础上，手工放入 .NET 8 桌面运行时（dotnet.exe、hostfxr.dll、hostpolicy.dll 与 shared 目录）组装而成，runtimeconfig 使用 includedFrameworks 写法。

## 技术说明

- C# WinForms / .NET 8，无第三方 NuGet 包
- 聊天请求：POST `{接口地址}/chat/completions`，带 system 人设 + 历史消息 + 角色温度
- 源码结构：`Program.cs` 入口、`MainForm.cs` 界面、`Models.cs` 数据与本地存储、`ChatClient.cs` 接口调用
