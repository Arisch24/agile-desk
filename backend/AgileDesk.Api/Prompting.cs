namespace AgileDesk.Api;

public static class Prompting
{
    // Escaping every "<" means no tag can be built, so untrusted text can't close a delimiter early.
    public static string Escape(string s) => s.Replace("<", "&lt;");
}
