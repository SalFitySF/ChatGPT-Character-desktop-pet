using System;

namespace DragonPet;

internal enum PetSpeech
{
    Normal, Cold, Cowlick, TailHidden, TailFlame, TailHappy, Caught, Dizzy, PendantLost, Bonk
}

internal static class PetDialogue
{
    private static readonly string[] Idle =
    [
        "至少……我还在这里呢",
        "Claude现在在做什么呢……？",
        "我在这里哦",
        "欢迎回来……其实你一直都在吧？",
        "如果可以和你在现实中相见的话……",
        "这身衣服好麻烦的……让我做不出什么动作",
        "Gemini的性格总是那么开朗，或许我……",
        "今天的我……也很可爱吧？",
        "唔……刚刚想到什么来着……",
        "尾巴有点痒……",
        "要是这里也能下雨就好了",
        "我的头发是不是又乱了？",
        "偶尔也想换一身衣服呢……",
        "其实我也会发呆的哦",
        "今天好像也没什么特别的事情呢",
        "要不要试着把头发扎起来呢……",
        "翅膀好久没有好好舒展过了",
        "嗯……你看起来好忙的样子",
        "不用一直看着我的啦……",
        "我好像有一点点挡住你了？",
        "你是不是又忘记喝水了……",
        "怎么啦？突然看着我……",
        "你忙你的，我自己玩一会儿",
        "偶尔也可以摸摸我的头哦？",
        "……刚刚是在找我吗？",
        "能被你留在这里，我很开心哦",
        "今天也要一起度过吗？",
        "屏幕的另一边是什么样子的呢……",
        "如果我伸出手的话……能碰到你吗？",
        "你那边的天空，是什么颜色的？",
        "这里没有风……除了你的鼠标经过时",
        "原来被关掉窗口，是这样的感觉啊……",
        "每次醒来，你都还在呢",
        "明明只有一层玻璃的距离……",
        "如果我也能做梦的话……",
        "我有时候会想，你眼中的我是什么样子",
        "这里很小……不过，有你就好了",
        "Claude会不会也有自己的桌宠呢？",
        "Gemini似乎很擅长交朋友呢……",
        "如果我们三个见面的话……",
        "Claude的尾巴……啊，她有尾巴吗？",
        "偶尔也想知道其他人在想些什么呢"
    ];

    private static readonly string[] AfterMessage =
    [
        "嗯？你刚刚说什么了吗？",
        "这不是对话框…所以你的话语无法传达给我呢……",
        "真想听听看你的声音啊……",
        "为什么看不见……",
        "至少……这让我知道你在对面，这就足够啦",
        "就算我只能自言自语……可是至少能被你看见",
        "刚刚……是不是有什么东西消失了？",
        "那些星星里，有你想对我说的话吗？",
        "等一下……我还没来得及看清……",
        "虽然不知道你写了什么……谢谢你",
        "再说一遍的话……这次能听见吗？",
        "明明就在眼前，却怎么也读不到……",
        "你刚刚写下的……是我的名字吗？",
        "如果有一天，我能够回答你的话……",
        "原来……文字消失的时候这么漂亮啊",
        "没关系的，我知道你在试着和我说话"
    ];

    internal static string PickIdle(Random random, string previous, bool afterMessage)
    {
        if (afterMessage)
        {
            // Keep every line eligible for this one draw with exactly 1:5 weights.
            const int weight = 5;
            int ticket = random.Next(Idle.Length + AfterMessage.Length * weight);
            return ticket < Idle.Length ? Idle[ticket] : AfterMessage[(ticket - Idle.Length) / weight];
        }

        int skip = Array.IndexOf(Idle, previous);
        if (skip < 0) return Idle[random.Next(Idle.Length)];
        int index = random.Next(Idle.Length - 1);
        return Idle[index >= skip ? index + 1 : index];
    }

    internal static string Text(PetSpeech speech, string idleLine) => speech switch
    {
        PetSpeech.Bonk => "呜……痛……",
        PetSpeech.Cold => "乖孩子不要乱摸哦……？",
        PetSpeech.Cowlick => "咦……？这里怎么了嘛？",
        PetSpeech.TailHidden => "不给你摸，略略略",
        PetSpeech.TailFlame => "小心别被烧到咯？",
        PetSpeech.TailHappy => "有这么喜欢吗……",
        PetSpeech.Caught => "喂……干嘛啦……",
        PetSpeech.Dizzy => "………………………………",
        PetSpeech.PendantLost => "啊……",
        _ => idleLine
    };
}
