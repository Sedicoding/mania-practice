using System;
using System.IO;
using System.Linq;
using osu.Framework;
using osu.Framework.Platform;
using osu.Game.Practice;

namespace Mania.Practice.Desktop
{
    internal static class Program
    {
        [STAThread]
        public static void Main(string[] args)
        {
            string[] imports = args.Where(arg => !arg.StartsWith('-')).Select(Path.GetFullPath).ToArray();
            using var host = Host.GetSuitableDesktopHost("mania.practice", new HostOptions
            {
                FriendlyGameName = "mania.practice",
                PortableInstallation = args.Contains("--portable"),
            });
            using var game = new PracticeGame(imports);
            host.Run(game);
        }
    }
}
