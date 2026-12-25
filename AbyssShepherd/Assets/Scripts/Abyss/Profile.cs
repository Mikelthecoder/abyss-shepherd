namespace Abyss
{
    /// <summary>Конфигурация запуска: какие методы включены с первого кадра. «До» — ни одного.</summary>
    public static class Profile
    {
        public static readonly int[] Enabled = { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13 };
        public static void Apply() { foreach (var m in M.All) m.On = System.Array.IndexOf(Enabled, m.Id) >= 0; }
    }
}
