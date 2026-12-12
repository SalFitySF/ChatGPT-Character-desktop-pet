namespace DragonPet;

internal enum PetSpeech
{
    Normal, Cold, Cowlick, TailHidden, TailFlame, TailHappy, Caught, Dizzy, PendantLost, Bonk
}

internal static class PetDialogue
{
    internal static string Text(PetSpeech speech) => speech switch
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
        _ => "至少……我还在这里呢"
    };
}
