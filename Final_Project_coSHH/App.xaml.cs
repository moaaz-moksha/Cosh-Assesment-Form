using COSHH_App;
using System.Windows;

namespace cosh_assessment_marwan
{
    public partial class App : Application
    {
        public static MainWindow MainWindowInstance { get; private set; }

        protected override void OnStartup(StartupEventArgs e)
        {
            QuestPDF.Settings.License = QuestPDF.Infrastructure.LicenseType.Community;

            base.OnStartup(e);

            // إنشاء النافذة الرئيسية وإخفاؤها في البداية
            MainWindowInstance = new MainWindow();
            MainWindowInstance.Hide();
        }
    }
}