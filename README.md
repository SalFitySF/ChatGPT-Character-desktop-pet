# GPT 桌宠

**简体中文** · [English](README.en.md)

第一次见面时，她会出现在你桌面的右下角。白头发，紫眼睛，头顶那撮呆毛比两只龙角还要高一点。

你忙的时候，她就待在一旁，偶尔眨眨眼，晃晃尾巴。要是鼠标刚好从她面前经过……咦，她的眼睛是不是跟着转了一下？

| 戳一下呆毛 | 她在偷看自己的尾巴 | 从桌角弹回来啦 |
| :---: | :---: | :---: |
| <img src="assets/previews/cowlick.gif" width="240" alt="呆毛晃了起来，她头顶冒出一个问号" /> | <img src="assets/previews/tail-wag.gif" width="240" alt="她朝尾巴看去，尾尖轻快地来回摇晃" /> | <img src="assets/previews/corner-rebound.gif" width="240" alt="松开鼠标，她从桌面右下角弹起又落下" /> |

## 给她腾个小角落

在 **Windows x64** 上装好 [.NET 10 桌面运行时](https://dotnet.microsoft.com/download/dotnet/10.0)，双击 `GPT.exe` 就能见到她了。手头只有源码的话，往下翻到「从源码运行」就好。

按住鼠标左键，把她拖到喜欢的位置。她会记住这里，下次还来。试着把她拖出屏幕边缘再松手，她就会弹回来。

她的小窗口透明、置顶，不占任务栏。多点几次启动图标也召唤不出第二只哦。

想逗逗她？试试点一下尾巴。她有时会把尾巴藏到身后，有时又高兴得摇个不停。还有一种可能……看到尾尖那簇紫色的小火苗了吗？

## 她还有几句悄悄话

**右键点她 → 设置 → 取消勾选「剩余额度」和「重置倒计时」→ 返回**。原来放数字的地方，就留给她说话了。

这时候再戳戳她的呆毛，看看那个小问号是什么意思。

> 咦……？这里怎么了嘛？

如果你用的是 [v0.20.1](https://github.com/SalFitySF/ChatGPT-Character-desktop-pet/pull/14) 或更新的版本，试试点一下那行字，输入「晚安啦」再按回车。等字散成紫色的星星，她也许会把最后一颗留给你做梦。

还没到睡觉的时候？也可以跟她说「我回来了」，或者让鼠标从她的刘海上来回掠过。要是从上往下划得太快，她会委屈地把眼睛眯成 `><`。

这些短句只在本机匹配，她的回复都是预先写好的。

## 右键菜单里还有什么？

- **看额度** · 如果你在这台电脑上用 ChatGPT 账号登录了 Codex，她能通过本机的 [Codex App Server](https://learn.chatgpt.com/docs/app-server#6-rate-limits-chatgpt) 显示剩余百分比和距离重置的时间。没装 Codex 也可以照常和她玩。
- **调大小** · 在「设置」里可以调整她的大小和菜单不透明度，也能单独开关两项额度信息。改好就会自动保存。
- **说再见** · 选「设置」里的「退出桌宠」。先别急着移开视线，她还有个小小的告别动作。

## 从源码运行

安装 [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) 后，在仓库根目录打开 PowerShell，运行下面两行。

```powershell
dotnet publish .\DragonPet.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:EnableSingleFileAnalyzer=false -p:DebugType=None -o .\release
.\release\GPT.exe
```

想看看她是怎么动起来的？[src/](src/) 里有交互逻辑、动画渲染和菜单代码，[assets/](assets/) 里能找到立绘、拆分图层、图标和预览动图。实际看到的动画帧率会受显示器刷新率和系统负载影响。

## 关于她的模样

她的造型参考了 **ZipZipPipe** 笔下的 [ChatGPT 白紫龙娘](https://github.com/HABAI182/ai-girls-atlas/blob/main/characters/gpt/README.md)。从[这张正面立绘](assets/GPT-front.png)到桌面上会动的她，连那撮呆毛都有自己单独的图层。
