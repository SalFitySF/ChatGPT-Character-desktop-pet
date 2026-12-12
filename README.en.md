# GPT Desktop Pet

[简体中文](README.md) · **English**

The first time you meet her, she’ll be in the bottom-right corner of your desktop. Look for white hair, violet eyes, and one stubborn curl that sticks up just a little higher than her horns.

While you work, she keeps you company with the occasional blink or swish of her tail. Move your cursor past her face, though… did her eyes just follow it?

| Poke that curl | Catch her watching her tail | A little corner bounce |
| :---: | :---: | :---: |
| <img src="assets/previews/cowlick.gif" width="240" alt="Her curl wobbles and a question mark appears above her head" /> | <img src="assets/previews/tail-wag.gif" width="240" alt="She glances at her tail as the tip swishes back and forth" /> | <img src="assets/previews/corner-rebound.gif" width="240" alt="She springs out of the bottom-right corner and lands again" /> |

## Make a little room for her

On **Windows x64**, install the [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0), then double-click `GPT.exe`. If you have the source code, skip down to “Run from source” first.

Hold the left mouse button and drag her to a spot you like. She’ll remember it next time. Drag her past the edge of the screen and let go to see her bounce back.

Her transparent window stays on top and out of your taskbar. And if you launch the app twice? Still just one dragon.

Try tapping her tail. Sometimes she tucks it behind her back. Sometimes she gives it a happy little wag. And every so often… see that tiny violet flame at the tip?

## A few words from her

**Right-click her → 设置 (Settings) → uncheck both 剩余额度 (Remaining quota) and 重置倒计时 (Reset countdown) → 返回 (Back).** Now she has the space where the numbers used to be.

Give that curl another poke. This time you’ll find out what the question mark means.

> 咦……？这里怎么了嘛？<br>
> Huh…? What’s going on up there?

In [v0.20.1](https://github.com/SalFitySF/ChatGPT-Character-desktop-pet/pull/14) and later, click the text, type `晚安啦` (“nighty-night”), and press Enter. As the letters scatter into violet stars, she might just save the last one for your dreams.

Too early for bed? Try `我回来了` (“I’m back!”) or sweep your cursor back and forth across her bangs. Go too fast over the top of her head, though, and she’ll scrunch up her eyes like this → `><`

She matches familiar phrases on your computer and picks from replies written for her in Chinese.

## What else is in the right-click menu?

- **Check your quota.** If you’ve signed in to Codex on this computer with your ChatGPT account, she can show the percentage remaining and time until reset through the local [Codex App Server](https://learn.chatgpt.com/docs/app-server#6-rate-limits-chatgpt). You can still play with her without Codex.
- **Get comfortable.** Open 设置 (Settings) to change her size, adjust the menu opacity, or show either quota item independently. Your preferences are saved automatically.
- **Say goodbye.** Choose 退出桌宠 (Quit) under 设置 (Settings). Stick around for a second. She has a little farewell for you.

## Run from source

Install the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0), then run these two lines in PowerShell from the repository root.

```powershell
dotnet publish .\DragonPet.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:EnableSingleFileAnalyzer=false -p:DebugType=None -o .\release
.\release\GPT.exe
```

Curious how she moves? [src/](src/) contains the interaction logic, animation renderer, and menus. [assets/](assets/) holds the artwork, individual layers, icons, and preview GIFs. The frame rate you see depends on your display’s refresh rate and system load.

## About her design

Her look is inspired by **ZipZipPipe**’s [white-and-lavender ChatGPT dragon girl](https://github.com/HABAI182/ai-girls-atlas/blob/main/characters/gpt/README.md). It all started with [this front view](assets/GPT-front.png). Now even that little curl has a layer of its own.
