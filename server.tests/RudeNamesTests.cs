namespace Asteroids.Server.Tests;

public class RudeNamesTests
{
    [Theory]
    // Written plainly, in both languages, alone or among other words.
    [InlineData("Fuck")] [InlineData("Big ass")] [InlineData("motherfucker")] [InlineData("Kuk")] [InlineData("FITTAN")] [InlineData("en stor hora")]
    [InlineData("Rövhål")] [InlineData("kåt")] [InlineData("BigShit")] [InlineData("Heil Hitler")] [InlineData("kkk")]
    // Disguised.
    [InlineData("f u c k")] [InlineData("K.U.K")] [InlineData("sh1t")] [InlineData("$h!t")] [InlineData("shit1")] [InlineData("Kuk69")]
    [InlineData("shiiiit")] [InlineData("Asss")] [InlineData("xX_fuck_Xx")] [InlineData("fück")] [InlineData("ｆｕｃｋ")] [InlineData("𝐟𝐮𝐜𝐤")] [InlineData("f\u0336u\u0336c\u0336k")]
    [InlineData("shіt")] // With a Cyrillic і.
    [InlineData("🚀 fuck 🚀")]
    public void Rude_names_are_recognized(string name) => Assert.True(RudeNames.IsRude(name));

    [Theory]
    [InlineData("")] [InlineData("Linus")] [InlineData("Åsa Öberg")] [InlineData("🚀🚀")] [InlineData("1337")]
    // They contain a rude word, or are close to one.
    [InlineData("Scunthorpe")] [InlineData("Hancock")] [InlineData("Peacock")] [InlineData("Cassandra")] [InlineData("Thora")] [InlineData("Takeshita")]
    [InlineData("Miss Hit")] [InlineData("OrbitChaser")] [InlineData("orbitchaser")] [InlineData("Who Reads")] [InlineData("Therapist")] [InlineData("Nazim")]
    [InlineData("Kat")] [InlineData("Niger")] [InlineData("Kock")] [InlineData("Hero")] [InlineData("A B C")] [InlineData("Analys")] [InlineData("Assar")]
    // Ordinary words in the other language, or names.
    [InlineData("Slut")] [InlineData("Sex")] [InlineData("Dick")] [InlineData("Fan")] [InlineData("Prick")]
    public void Other_names_are_fine(string name) => Assert.False(RudeNames.IsRude(name));
}
