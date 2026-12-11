namespace ProofCV.Application.Verification;

public static class FreeMailDomains
{
    public static readonly HashSet<string> Set = new(StringComparer.OrdinalIgnoreCase)
    { "gmail.com","googlemail.com","outlook.com","hotmail.com","live.com","yahoo.com","icloud.com","me.com","proton.me","protonmail.com","aol.com","gmx.com","yandex.com","mail.ru" };
}
