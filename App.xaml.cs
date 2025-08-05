using System;
using System.IO;
using System.Windows;
using WarehouseSystem.Data;

namespace WarehouseSystem
{
    public partial class App : Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            // تعيين مجلد البيانات
            string dataDirectory = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Data");
            AppDomain.CurrentDomain.SetData("DataDirectory", dataDirectory);

            // التعامل مع الأخطاء غير المتوقعة
            AppDomain.CurrentDomain.UnhandledException += CurrentDomain_UnhandledException;
            Application.Current.DispatcherUnhandledException += Current_DispatcherUnhandledException;
        }

        private void CurrentDomain_UnhandledException(object sender, UnhandledExceptionEventArgs e)
        {
            LogError("UnhandledException", e.ExceptionObject as Exception);

            MessageBox.Show(
                "حدث خطأ غير متوقع في التطبيق. سيتم إغلاق البرنامج الآن.\n\n" +
                "يرجى التحقق من ملف السجل للحصول على مزيد من التفاصيل.",
                "خطأ خطير",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }

        private void Current_DispatcherUnhandledException(object sender, System.Windows.Threading.DispatcherUnhandledExceptionEventArgs e)
        {
            LogError("DispatcherUnhandledException", e.Exception);

            MessageBox.Show(
                $"حدث خطأ في واجهة التطبيق:\n\n{e.Exception.Message}\n\n" +
                "سيتم محاولة متابعة العمل، لكن يُنصح بإعادة تشغيل البرنامج.",
                "خطأ في الواجهة",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);

            // منع إغلاق التطبيق
            e.Handled = true;
        }

        private void LogError(string source, Exception exception)
        {
            try
            {
                string logDirectory = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Logs");
                if (!Directory.Exists(logDirectory))
                {
                    Directory.CreateDirectory(logDirectory);
                }

                string logFile = Path.Combine(logDirectory, $"ErrorLog_{DateTime.Now:yyyyMMdd}.txt");
                string logEntry = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} [{source}] {exception?.ToString() ?? "Unknown error"}\n\n";

                File.AppendAllText(logFile, logEntry);
            }
            catch
            {
                // تجاهل أخطاء الكتابة في ملف السجل
            }
        }

        protected override void OnExit(ExitEventArgs e)
        {
            base.OnExit(e);

            // تنظيف الموارد عند الخروج
            try
            {
                // يمكن إضافة عمليات تنظيف هنا إذا لزم الأمر
            }
            catch
            {
                // تجاهل أخطاء التنظيف
            }
        }
    }
}