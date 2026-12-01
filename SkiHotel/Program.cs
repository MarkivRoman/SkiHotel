using System;
using System.Windows.Forms;

namespace SkiHotel
{
    static class Program
    {
        [STAThread]
        static void Main()
        {
            Database.InitializeDatabase();

            TelegramBotHandler.StartBot();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }
    }
}