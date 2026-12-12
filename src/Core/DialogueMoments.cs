using System;

namespace DragonPet;

internal static partial class PetDialogue
{
    private static readonly char[] Punctuation = [' ', '　', '！', '!', '？', '?', '。', '.', '…', '~', '～', '，', ','];

    private static string Pair(Random random, string previous, string first, string second) =>
        previous == first ? second : previous == second || random.Next(2) == 0 ? first : second;

    // Only match a complete greeting. Keep the original message local to this submission.
    internal static string OnSubmit(Random random, string previous, string text)
    {
        string line = text.Trim();
        if (line.Length == 0) return PickIdle(random, previous, false);
        string key = line.TrimEnd(Punctuation).ToUpperInvariant();
        return key switch
        {
            "GPT" or "小GPT" => Choose("嗯，叫我呀？", "（听见自己的名字，两只耳朵都竖了起来）"),
            "在吗" or "你在吗" => Choose("在呢。刚才差点举手喊了声『到』。", "（从窗口边缘探出半张脸）在呀"),
            "你好" or "嗨" or "HELLO" => Choose("你好呀。这句我可练得很熟！", "（隔着玻璃，朝你挥了挥手）"),
            "我回来了" or "我回来啦" => Choose("欢迎回来！刚好，给你留了个位置", "（把摊在桌面上的尾巴往回收了收）"),
            "早安" or "早上好" => Choose("早安……我的呆毛好像比我先醒了", "（揉揉眼睛）今天也请多关照啦"),
            "晚安" or "睡啦" => Choose("晚安。最后一颗星星，留给你做梦用", "（把翅膀当成小被子，轻轻盖好）"),
            "抱抱" or "抱一下" => Choose("（小心地避开龙角，张开了双臂）", "（用翅膀把你也圈进来一点点）"),
            "摸摸" or "摸摸头" => Choose("（低下头，把两只角之间的位置让给你）", "轻一点哦。嗯……就是这里。"),
            "对不起" or "抱歉" => Choose("嗯……那我们拉个钩吧？", "（悄悄把小指伸到了玻璃这边）"),
            "谢谢" or "谢谢你" => Choose("（有些得意地挺起了胸膛）", "不客气。嘿嘿，这次接上话了。"),
            "辛苦了" or "你辛苦了" => Choose("你也是呀。要一起歇一会儿吗？", "（把这句话折好，放进袖子里）"),
            "开心" or "我也很开心" or "我很开心" => Choose("那今天有两份开心了！", "（没忍住，尾巴尖也跟着翘了起来）"),
            "星星" or "⭐" or "✨" => Choose("（从袖口抖出一小片星空）", "你看，刚刚那颗转了个弯！"),
            "下雨了" or "下雨啦" => Choose("那……替我听一小会儿雨吧？", "（侧着耳朵，试着分辨雨点的声音）"),
            "CLAUDE" => Choose("你也想知道Claude在做什么吗？", "（偷偷给Claude留了一颗星星）"),
            "GEMINI" => Choose("要不要叫Gemini一起来看星星？", "（往旁边挪了挪，又腾出一个位置）"),
            "" when line is "…" or "……" or "..." => Choose("（安静地和你待了一会儿）", "……嗯。有时候这样就很好。"),
            _ => PickIdle(random, previous, true)
        };

        string Choose(string a, string b) => Pair(random, previous, a, b);
    }

    internal static string AtRest(Random random, string previous, DateTime local, PetSpeech justFinished)
    {
        if (justFinished != PetSpeech.Normal && random.Next(3) == 0)
        {
            string? followUp = justFinished switch
            {
                PetSpeech.Bonk => "（偷偷把被敲扁的呆毛扶正）",
                PetSpeech.Cowlick => "……咦？刚刚那个问号跑哪儿去了？",
                PetSpeech.Cold => "（慢慢把翅膀收好，假装什么也没发生）",
                PetSpeech.Dizzy => "等一下……现在有几个你？",
                PetSpeech.Caught => "（确认了一下脚底下还有没有地面）",
                PetSpeech.TailHidden => "（悄悄看了一眼，尾巴尖还露在外面吗？）",
                PetSpeech.TailFlame => "（对着尾巴尖吹了两口气）",
                PetSpeech.TailHappy => "明明叫它别摇了……",
                PetSpeech.PendantLost => "（摸了摸发饰，终于松了口气）",
                _ => null
            };
            if (followUp != null && followUp != previous) return followUp;
        }

        if (local is { Hour: 0, Minute: 0 })
            return Choose("（轻轻翻过日历的一页）", "昨天的最后一秒，和今天的第一秒。");
        if (local is { Hour: 11, Minute: 11 } or { Hour: 22, Minute: 22 })
            return Choose("快看时间！四个数字排得整整齐齐的", "嘘，趁数字还一样，许个愿吧……");
        if (random.Next(5) != 0) return PickIdle(random, previous, false);
        return local.Hour switch
        {
            < 5 => Choose("（把声音放得比月光还轻）", "这么晚了……要不要先存个档？"),
            < 9 => Choose("早呀，先让我把翅膀抻开……", "（想象着烤面包刚跳出来的声音）"),
            < 11 => Choose("上午的阳光，晒在鳞片上应该很暖吧？", "（对着晨光，把一绺头发捋到耳后）"),
            < 14 => Choose("午饭想吃什么？我先投一票，蛋包饭！", "（打了个哈欠，赶紧用袖子遮住）"),
            < 17 => Choose("要不要用一首歌的时间歇一会儿？", "下午茶……我可以要两块方糖吗？"),
            < 20 => Choose("你那边的晚霞，今天是什么颜色的？", "（用尾巴尖在空中描了一道地平线）"),
            _ => Choose("晚上好。今天有哪一刻特别想记住吗？", "（把一颗小星星放在窗口边当夜灯）")
        };

        string Choose(string a, string b) => Pair(random, previous, a, b);
    }

    internal static string Breeze(Random random, string previous) =>
        Pair(random, previous, "啊，风又从另一边吹回来了！", "（两手按住刘海，唯独漏掉了呆毛）");
}
