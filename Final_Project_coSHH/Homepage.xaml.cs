using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace cosh_assessment_marwan
{
    public partial class Homepage : Page
    {
        public Homepage()
        {
            InitializeComponent();
        }

        private void Category_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            // فتح النافذة الرئيسية
            App.MainWindowInstance.Show();

            // إغلاق نافذة Login الحالية
            Window currentWindow = Window.GetWindow(this);
            currentWindow?.Close();
        }
    }
}