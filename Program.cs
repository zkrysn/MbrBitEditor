using System;
using System.IO;
using System.Windows.Forms;

namespace MbrBitEditor
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            Application.ThreadException += delegate(object sender, System.Threading.ThreadExceptionEventArgs e)
            {
                ReportFatalOrError("Arayüz Hatası", e.Exception);
            };

            AppDomain.CurrentDomain.UnhandledException += delegate(object sender, UnhandledExceptionEventArgs e)
            {
                Exception ex = e.ExceptionObject as Exception;
                ReportFatalOrError("Beklenmeyen Uygulama Hatası", ex ?? new Exception(Convert.ToString(e.ExceptionObject)));
            };

            try
            {
                Application.Run(new MainForm());
            }
            catch (Exception ex)
            {
                ReportFatalOrError("Başlatma Hatası", ex);
            }
        }

        private static void ReportFatalOrError(string title, Exception ex)
        {
            string details = ex != null ? ex.ToString() : "Bilinmeyen hata";
            try
            {
                string logPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "MbrBitEditor_error.log");
                File.AppendAllText(logPath,
                    string.Format("[{0}] {1}\r\n{2}\r\n\r\n", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"), title, details));
            }
            catch
            {
                // Ignore logging failure
            }

            try
            {
                MessageBox.Show(
                    string.Format("{0}:\r\n\r\n{1}", title, ex != null ? ex.Message : details),
                    "MBR Bit Düzenleyici — Hata",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
            catch
            {
                // Ignore UI error if message box cannot be displayed
            }
        }
    }
}
