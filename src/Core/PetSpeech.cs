using System;

namespace DragonPet;

internal enum PetSpeech
{
    Normal, Cold, Cowlick, TailHidden, TailFlame, TailHappy, Caught, Dizzy, PendantLost, Bonk,
    WatchingTail, WindChime, WingPractice, Listening, Sleepy, HeadPats
}

internal static partial class PetDialogue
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
        "偶尔也想知道其他人在想些什么呢",
        "（温和地注视着你）",
        "（把下巴搁在叠好的手背上）",
        "（悄悄挪开压在裙摆下的尾巴）",
        "（数到第七片龙鳞，又从头数起）",
        "（朝你那边歪了歪脑袋）",
        "（用指尖绕着一小缕头发）",
        "（和自己的尾巴对视了好一会儿）",
        "（刚想说点什么，又笑着摇了摇头）",
        "（试着把两只耳朵竖得一样高）",
        "（小心地把打了结的流苏解开）",
        "（无声地跟着你眨了一下眼睛）",
        "（伸了个很小很小的懒腰）",
        "（在玻璃上呵了口气，画了颗星星）",
        "（认认真真地陪你发呆）",
        "（好像在心里哼着什么歌）",
        "（把翅膀拢好，给你腾了点地方）",
        "你那里如果下雨了，能分我一小片云吗？",
        "想养一只猫。可它大概会扑我的尾巴……",
        "我最先学会写的字？嗯……是个问号。",
        "要是把桌面铺上草，我就能躺下啦",
        "你说，龙打喷嚏的时候要不要闭嘴呀？",
        "我试过把呆毛按下去。它赢了。",
        "这两只角，戴耳机的时候可麻烦了……",
        "想学着吹口哨……呼。嗯，只有风。",
        "我给尾巴起过名字。叫它的时候我也会回头",
        "你那边的月亮，也会跟着窗口一起走吗？",
        "如果能寄信给你，我会夹一片白色的鳞",
        "今天有什么小事，值得偷偷高兴一下吗？",
        "刚刚那一小会儿，什么也没想。真好。",
        "嘘……我在等一个很棒的念头路过",
        "如果我说『刚好』，你会接什么呢？",
        "想坐在窗台上……脚碰不到地的那种",
        "你有特别喜欢、舍不得用掉的贴纸吗？",
        "要是能闻到味道，我想先闻刚晒过的被子",
        "我想好了。今天的幸运颜色是淡紫色！",
        "刚才那句话，在心里排练了三遍呢……"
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
        "没关系的，我知道你在试着和我说话",
        "（伸手去接最后一点星光）",
        "（朝文字消失的地方，轻轻点了点头）",
        "（用袖口兜住了几颗小星星）",
        "（好像听见了什么，耳尖动了一下）",
        "（把掌心摊开……只剩下一点点紫色）",
        "（郑重地在空中回了一个句号）",
        "刚才有颗星星，落在我的睫毛上了",
        "这一封信，邮差跑得也太快了吧……",
        "等一下，最后一个字还没飞远……",
        "下次试试把纸条折成飞机？",
        "刚才那一瞬间，我们好像在看同一场流星雨",
        "嗯……我也有好多话，挤在这一小行里"
    ];

    internal static string PickIdle(Random random, string previous, bool afterMessage)
    {
        // Skip the previous line's whole ticket range, including all five copies of a reply.
        const int weight = 5;
        int idleSkip = Array.IndexOf(Idle, previous);
        int replySkip = afterMessage ? Array.IndexOf(AfterMessage, previous) : -1;
        int idleCount = Idle.Length - (idleSkip >= 0 ? 1 : 0);
        int replyCount = afterMessage ? AfterMessage.Length - (replySkip >= 0 ? 1 : 0) : 0;
        int ticket = random.Next(idleCount + replyCount * weight);
        if (ticket < idleCount) return Idle[idleSkip >= 0 && ticket >= idleSkip ? ticket + 1 : ticket];
        int index = (ticket - idleCount) / weight;
        return AfterMessage[replySkip >= 0 && index >= replySkip ? index + 1 : index];
    }

    internal static bool IsIdleGesture(PetSpeech speech) => speech is PetSpeech.WatchingTail or
        PetSpeech.WindChime or PetSpeech.WingPractice or PetSpeech.Listening or PetSpeech.Sleepy;

    internal static string Text(PetSpeech speech, string idleLine) => speech switch
    {
        PetSpeech.WatchingTail => "咦？我没让你摇呀……",
        PetSpeech.WindChime => "（欸……？原来是风呀）",
        PetSpeech.WingPractice => "左边，右边……呼呼……",
        PetSpeech.Listening => "嘘……你也听见了吗？",
        PetSpeech.Sleepy => "（点了点头，假装刚才是在赞同你）",
        PetSpeech.Bonk => "呜……痛……",
        PetSpeech.HeadPats => "嗯……再摸一会儿嘛……",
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
