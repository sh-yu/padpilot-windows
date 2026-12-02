using System.Text;

namespace PadPilot;

internal enum KeyboardLayout { English, Korean, Symbols }

internal sealed class KeyboardText
{
    private const string Initials = "ㄱㄲㄴㄷㄸㄹㅁㅂㅃㅅㅆㅇㅈㅉㅊㅋㅌㅍㅎ";
    private const string Vowels = "ㅏㅐㅑㅒㅓㅔㅕㅖㅗㅘㅙㅚㅛㅜㅝㅞㅟㅠㅡㅢㅣ";
    private const string Finals = " ㄱㄲㄳㄴㄵㄶㄷㄹㄺㄻㄼㄽㄾㄿㅀㅁㅂㅄㅅㅆㅇㅈㅊㅋㅌㅍㅎ";
    private readonly StringBuilder raw = new();

    public bool Append(char value)
    {
        if (raw.Length >= 240)
            return false;
        raw.Append(value);
        return true;
    }

    public void Backspace()
    {
        if (raw.Length != 0)
            raw.Length--;
    }

    public void Clear() => raw.Clear();

    public override string ToString()
    {
        var result = new StringBuilder(raw.Length);
        var initial = -1;
        var vowel = -1;
        var final = 0;
        var finalPrefix = 0;
        var finalTail = -1;

        void Flush()
        {
            if (initial >= 0 && vowel >= 0)
                result.Append((char)(0xAC00 + ((initial * 21 + vowel) * 28 + final)));
            else if (initial >= 0)
                result.Append(Initials[initial]);
            else if (vowel >= 0)
                result.Append(Vowels[vowel]);

            initial = vowel = finalTail = -1;
            final = finalPrefix = 0;
        }

        foreach (var chunk in raw.GetChunks())
        foreach (var symbol in chunk.Span)
        {
            var nextInitial = Initials.IndexOf(symbol);
            var nextVowel = Vowels.IndexOf(symbol);
            if (nextVowel >= 0)
            {
                if (final != 0)
                {
                    var next = finalTail;
                    final = finalPrefix;
                    Flush();
                    initial = next;
                    vowel = nextVowel;
                }
                else if (vowel < 0)
                {
                    vowel = nextVowel;
                }
                else
                {
                    var combined = CombineVowel(Vowels[vowel], symbol);
                    if (combined != '\0')
                        vowel = Vowels.IndexOf(combined);
                    else
                    {
                        Flush();
                        vowel = nextVowel;
                    }
                }
            }
            else if (nextInitial >= 0)
            {
                var nextFinal = Finals.IndexOf(symbol);
                if (initial >= 0 && vowel >= 0 && nextFinal > 0)
                {
                    var combined = final == 0 ? '\0' : CombineFinal(Finals[final], symbol);
                    if (final == 0 || combined != '\0')
                    {
                        finalPrefix = final;
                        final = combined == '\0' ? nextFinal : Finals.IndexOf(combined);
                        finalTail = nextInitial;
                        continue;
                    }
                }

                Flush();
                initial = nextInitial;
            }
            else
            {
                Flush();
                result.Append(symbol);
            }
        }
        Flush();
        return result.ToString();
    }

    private static char CombineVowel(char first, char second) => (first, second) switch
    {
        ('ㅗ', 'ㅏ') => 'ㅘ', ('ㅗ', 'ㅐ') => 'ㅙ', ('ㅗ', 'ㅣ') => 'ㅚ',
        ('ㅘ', 'ㅣ') => 'ㅙ',
        ('ㅜ', 'ㅓ') => 'ㅝ', ('ㅜ', 'ㅔ') => 'ㅞ', ('ㅜ', 'ㅣ') => 'ㅟ',
        ('ㅝ', 'ㅣ') => 'ㅞ', ('ㅡ', 'ㅣ') => 'ㅢ',
        _ => '\0'
    };

    private static char CombineFinal(char first, char second) => (first, second) switch
    {
        ('ㄱ', 'ㅅ') => 'ㄳ', ('ㄴ', 'ㅈ') => 'ㄵ', ('ㄴ', 'ㅎ') => 'ㄶ',
        ('ㄹ', 'ㄱ') => 'ㄺ', ('ㄹ', 'ㅁ') => 'ㄻ', ('ㄹ', 'ㅂ') => 'ㄼ',
        ('ㄹ', 'ㅅ') => 'ㄽ', ('ㄹ', 'ㅌ') => 'ㄾ', ('ㄹ', 'ㅍ') => 'ㄿ',
        ('ㄹ', 'ㅎ') => 'ㅀ', ('ㅂ', 'ㅅ') => 'ㅄ',
        _ => '\0'
    };
}
