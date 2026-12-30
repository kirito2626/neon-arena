using System;
using System.Windows.Forms;

namespace NeonLauncher
{
    static class Program
    {
#if CONSOLE
        static int Main(string[] args)
        {
            LaunchOptions o = LaunchOptions.Parse(args);
            int code = CliRunner.Run(o);
            return code;
        }
#else
        [STAThread]
        static void Main(string[] args)
        {
            LaunchOptions o = LaunchOptions.Parse(args);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            try
            {
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
                Application.ThreadException += delegate(object sender, System.Threading.ThreadExceptionEventArgs e)
                {
                    MessageBox.Show("Непредвиденная ошибка лаунчера:\n" + e.Exception.Message, "Неоновая Арена", MessageBoxButtons.OK, MessageBoxIcon.Error);
                };
                Application.Run(new LauncherForm(o));
            }
            catch (Exception ex)
            {
                MessageBox.Show("Не удалось запустить лаунчер:\n" + ex.Message, "Неоновая Арена", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
#endif
    }
}
