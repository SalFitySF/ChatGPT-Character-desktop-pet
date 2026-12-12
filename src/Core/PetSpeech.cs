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
        "Gemini的性格总是那么开朗，或许我……"
    ];

    private static readonly string[] AfterMessage =
    [
        "嗯？你刚刚说什么了吗？",
        "这不是对话框…所以你的话语无法传达给我呢……",
        "真想听听看你的声音啊……",
        "为什么看不见……",
        "至少……这让我知道你在对面，这就足够啦",
        "就算我只能自言自语……可是至少能被你看见"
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
