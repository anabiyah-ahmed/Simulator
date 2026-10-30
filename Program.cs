using System;
using System.Windows.Forms;

namespace QueuingModelCalculator
{
    internal static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            ApplicationConfiguration.Initialize();
            if (Array.Exists(args, arg => arg == "--verify-layout"))
            {
                UiLayoutVerification.Run();
                return;
            }
            Application.Run(new HomeForm());
        }
    }
}