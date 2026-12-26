using System.Text.RegularExpressions;

// Never change user input, saved messages, nicknames, memories or diary entries.
internal static class CompanionName
{
    internal const string Project = "ReiSide";
    internal const string Display = "绫波丽";
    internal const string Product = Project + " · " + Display;
    internal const string Legacy = "凌波丽";
    internal const string FullPattern = "(?:" + Display + "|" + Legacy + ")";
    internal const string AddressPattern = "(?:" + FullPattern + "|小丽|丽丽|丽)";

    // Some models mirror the user's spelling. Only correct a new reply's
    // opening self-introduction, leaving quoted names and other text intact.
    internal static string ModelIntroduction(string reply)
    {
        if (!reply.Contains(Legacy)) return reply;
        const string opening = @"\A([\s….]*(?:(?:你好|您好|嗯)[\s…，。！,.!]+)?(?:我是(?:你的桌宠[，,])?|我叫|我的名字是|我就是)\s*)";
        return Regex.Replace(reply, opening + Legacy + @"(?=\z|[\s…，。！,.!])", "$1" + Display);
    }
}

// Format only new companion dialogue. Keep quoted material, code, URLs,
// ellipses, question marks and the user's original text intact.
internal static class DialogueText
{
    static readonly Regex stops=new Regex(
        @"「[^」]*」|『[^』]*』|“[^”]*”|`[^`]*`|。+");
    internal static string Format(string text)
    {
        if(string.IsNullOrEmpty(text)||text.IndexOf('。')<0)return text;
        string line=stops.Replace(text,delegate(Match m){
            if(m.Value[0]!='。')return m.Value;
            int end=m.Index+m.Length;
            if(m.Index==0||end==text.Length||char.IsWhiteSpace(text[end])||
               "，、！？!?…～".IndexOf(text[end])>=0||"，、！？!?…".IndexOf(text[m.Index-1])>=0)return "";
            return "，";
        });
        return string.IsNullOrWhiteSpace(line)?"……":line;
    }
}
