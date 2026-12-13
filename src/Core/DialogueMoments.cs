using System;
using System.Text;

namespace DragonPet;

internal static partial class PetDialogue
{
    private static readonly char[] Separators = " !?。.~,、:;—〜·♡♥❤()\uFE0F".ToCharArray();
    private const string Endings = "啦呀啊哇哦噢喔哟哒呢吧嘛唷呐咯哈诶欸哩鸭捏噜喽咧耶";
    private static readonly string[] Decorations = ["🌙", "💤", "😊", "🥰", "💕", "✨"];
    private static readonly string[] Names = ["CHATGPT", "小GPT", "GPT酱", "GPT"];

    private static string Phrase(string line)
    {
        // Fold full-width letters, spaces and punctuation before checking a complete phrase.
        string key = line.Normalize(NormalizationForm.FormKC).ToUpperInvariant().Replace(" ", "");
        if (key.StartsWith("...", StringComparison.Ordinal) && key.Trim(Separators).Length == 0)
            return "...";
        return key.Trim(Separators);
    }

    private static string WithoutAddress(string key)
    {
        // A name can stand alone or address the pet on either side of a greeting.
        foreach (string name in Names)
        {
            if (key == name) return "GPT";
            if (key.StartsWith(name, StringComparison.Ordinal))
            {
                string rest = key[name.Length..].TrimStart(Separators).TrimStart('呀', '啊').TrimStart(Separators);
                if (rest.AsSpan().Trim(Endings).IsEmpty) return "GPT";
                return rest;
            }
            if (key.EndsWith(name, StringComparison.Ordinal))
                return key[..^name.Length].TrimEnd(Separators);
        }
        return key;
    }

    private static string Pair(Random random, string previous, string first, string second) =>
        previous == first ? second : previous == second || random.Next(2) == 0 ? first : second;

    internal static bool IsGreeting(string text)
    {
        string key = Phrase(text.Trim());
        while (key.Length > 0)
        {
            string candidate = WithoutAddress(key);
            if (candidate is "你好" or "嗨" or "嗨嗨" or "哈喽" or "哈啰" or "HELLO" or "HI"
                or "早安" or "早" or "早上好" or "早安安" or "早早早" or "早晨好" or "GOODMORNING"
                or "在吗" or "你在吗" or "还在吗" or "你还在吗" or "我回来了" or "我回来" or "回来了")
                return true;
            if (candidate.Length < key.Length) key = candidate;
            else if (Endings.Contains(key[^1])) key = key[..^1].TrimEnd(Separators);
            else break;
        }
        return false;
    }

    // Only match a complete greeting. Keep the original message local to this submission.
    internal static string OnSubmit(Random random, string previous, string text)
    {
        string line = text.Trim();
        if (line.Length == 0) return PickIdle(random, previous, false);
        string key = Phrase(line);
        // Match first, then peel off one ending at a time. Both characters in 哈喽
        // can also be sentence endings, and ✨ can be the entire message.
        while (key.Length > 0)
        {
            string candidate = WithoutAddress(key);
            if (Reply(candidate) is string reply) return reply;
            if (candidate.Length < key.Length) key = candidate;
            else if (Endings.Contains(key[^1])) key = key[..^1].TrimEnd(Separators);
            else
            {
                string? emoji = Array.Find(Decorations, s => key.EndsWith(s, StringComparison.Ordinal));
                if (emoji is null) break;
                key = key[..^emoji.Length].TrimEnd(Separators);
            }
        }
        return PickIdle(random, previous, true);

        string? Reply(string phrase) => phrase switch
        {
            "GPT" => Choose("嗯，叫我呀？", "（听见自己的名字，两只耳朵都竖了起来）"),
            "在吗" or "你在吗" or "还在吗" or "你还在吗" or "在" or "你在" or "还在" or "你还在" or "在不在" or "你在不在" =>
                Choose("在呢。刚才差点举手喊了声『到』。", "（从窗口边缘探出半张脸）在呀"),
            "你好" or "嗨" or "嗨嗨" or "哈喽" or "哈啰" or "HELLO" or "HI" =>
                Choose("你好呀。这句我可练得很熟！", "（隔着玻璃，朝你挥了挥手）"),
            "我回来了" or "我回来" or "回来" or "回来了" or "我到家了" or "我到家" =>
                Choose("欢迎回来！刚好，给你留了个位置", "（把摊在桌面上的尾巴往回收了收）"),
            "早安" or "早" or "早上好" or "早安安" or "早早早" or "早晨好" or "GOODMORNING" =>
                Choose("早安……我的呆毛好像比我先醒了", "（揉揉眼睛）今天也请多关照啦"),
            "晚安" or "晚安了" or "晚安安" or "晚安晚安" or "好梦" or "做个好梦" or "GOODNIGHT" or "睡" or "睡了" or
            "我睡了" or "我睡" or "我先睡了" or "我先睡" or "睡觉" or "睡觉了" or "该睡觉了" or
            "我要睡觉了" or "我要睡觉" or "我去睡觉了" or "我去睡觉" or "我去睡了" or "我去睡" or
            "睡觉去" or "睡觉去了" or "我睡觉去" or "我睡觉去了" or "我先睡觉了" or "我先睡觉" =>
                Choose("晚安。最后一颗星星，留给你做梦用", "（把翅膀当成小被子，轻轻盖好）"),
            "抱抱" or "抱一下" or "抱抱我" or "想抱抱" or "求抱抱" or "给个抱抱" or "抱一抱" =>
                Choose("（小心地避开龙角，张开了双臂）", "（用翅膀把你也圈进来一点点）"),
            "摸摸" or "摸摸头" or "摸头" or "摸摸脑袋" or "摸摸你的头" or "摸摸小脑袋" =>
                Choose("（低下头，把两只角之间的位置让给你）", "轻一点哦。嗯……就是这里。"),
            "对不起" or "抱歉" or "不好意思" or "对不住" or "SORRY" =>
                Choose("嗯……那我们拉个钩吧？", "（悄悄把小指伸到了玻璃这边）"),
            "谢谢" or "谢谢你" or "谢谢了" or "多谢" or "谢了" or "谢谢谢谢" or "THANKS" or "THANKYOU" =>
                Choose("（有些得意地挺起了胸膛）", "不客气。嘿嘿，这次接上话了。"),
            "辛苦" or "辛苦了" or "辛苦你" or "辛苦你了" or "你辛苦" or "你辛苦了" or "今天辛苦了" or "今天也辛苦了" =>
                Choose("你也是呀。要一起歇一会儿吗？", "（把这句话折好，放进袖子里）"),
            "开心" or "我也很开心" or "我很开心" or "我也开心" or "好开心" or "我好开心" or "真开心" or "很开心" =>
                Choose("那今天有两份开心了！", "（没忍住，尾巴尖也跟着翘了起来）"),
            "星星" or "小星星" or "看星星" or "⭐" or "✨" or "🌟" or "☆" or "★" =>
                Choose("（从袖口抖出一小片星空）", "你看，刚刚那颗转了个弯！"),
            "下雨" or "下雨了" or "外面下雨了" or "外面下雨" or "下雨天" =>
                Choose("那……替我听一小会儿雨吧？", "（侧着耳朵，试着分辨雨点的声音）"),
            "CLAUDE" => Choose("你也想知道Claude在做什么吗？", "（偷偷给Claude留了一颗星星）"),
            "GEMINI" => Choose("要不要叫Gemini一起来看星星？", "（往旁边挪了挪，又腾出一个位置）"),
            "..." => Choose("（安静地和你待了一会儿）", "……嗯。有时候这样就很好。"),
            _ => null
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
                PetSpeech.HeadPats => "（悄悄把脑袋又往你手边蹭了蹭）",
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
