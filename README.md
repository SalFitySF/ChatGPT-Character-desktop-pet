# GPT 桌宠

双击 `release\GPT.exe`，角色会出现在桌面右下角。当前构建适用于 Windows x64，需要 .NET 10 Desktop Runtime。

- 移动指针时，角色的视线会跟随。指针快速从侧面横穿角色时，刘海和两侧前景卷发会顺着移动方向依次轻摆并回弹。闲置时前景发束会轻微左右摇曳，底层长发固定在角色身后。角色轻轻上下浮动、不定时眨眼，呆毛、翅膀和尾巴也会轻轻摆动。
- 在设置中可以调整角色大小、菜单不透明度，以及剩余额度、重置倒计时两项显示开关。设置和位置自动保存。

## 状态数据

账号额度通过本机 Codex 的 App Server 读取。若 Codex 已使用同一个 ChatGPT 账号登录，菜单用进度条和百分比显示剩余额度，并显示重置倒计时。拖动进度条填充的右端可以预览百分比，松手会弹回真实额度，拖动和回弹期间暂停刷新。点击「刷新」时，下方卡片立即显示最近确认的数值，取到新数据后自动更新。旧卡独立下落，拖动桌宠或菜单都不会改变轨迹。旧卡离屏后即可再次刷新。[Codex App Server 文档](https://learn.chatgpt.com/docs/app-server#6-rate-limits-chatgpt)

角色动画跟随 Windows 的画面合成节拍。可见帧率受显示器刷新率和系统负载影响。

## 从源码构建

```powershell
dotnet publish .\DragonPet.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:EnableSingleFileAnalyzer=false -p:DebugType=None -o .\release
```

## 角色参考

当前使用选定的透明正面立绘 `assets/GPT-front.png`。程序去除外层贴纸白边，独立绘制尾巴、翅膀、发梢、呆毛和表情图层。角色造型参考 ZipZipPipe 的ChatGPT白紫龙娘。[原设整理](https://github.com/HABAI182/ai-girls-atlas/blob/main/characters/gpt/README.md)
