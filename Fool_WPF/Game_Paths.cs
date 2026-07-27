using System;
using System.IO;

namespace Fool_WPF
{
    /// <summary>
    /// Every asset and data file lives next to the executable. Resolving them against
    /// Environment.CurrentDirectory used to break whenever the game was started from a
    /// different working directory (dotnet run, a shortcut, the debugger), so all paths go
    /// through here instead.
    /// </summary>
    static class Game_Paths
    {
        public static string Base => AppContext.BaseDirectory;

        public static string Cards => Path.Combine(Base, "Resources", "Cards");

        public static string Sound(string fileName) => Path.Combine(Base, "Sounds", fileName);

        public static string SavesDir => Path.Combine(Base, "Saves");

        public static string Save(string name) => Path.Combine(SavesDir, name + ".dat");

        public static string Settings => Path.Combine(Base, "Settings.dat");

        public static string Records => Path.Combine(Base, "Records.dat");

        public static void EnsureSavesDir()
        {
            if (!Directory.Exists(SavesDir))
                Directory.CreateDirectory(SavesDir);
        }
    }
}
