using System;

namespace GameProject {
    public static class Program {
        [STAThread]
        static void Main(string[] args) {
            using var game = new GameRoot(DevOptions.FromArgs(args));
            game.Run();
        }
    }
}
