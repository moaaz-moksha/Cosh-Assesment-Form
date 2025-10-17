using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace cosh_assessment_marwan
{
    public partial class Loginpage : Page
    {
        private const string DefaultUsernameText = "Username";
        private const string DefaultPasswordText = "Password";

        public Loginpage()
        {
            InitializeComponent();
            txtUsername.Text = DefaultUsernameText;
            txtUsername.Foreground = Brushes.Gray;
            txtPasswordPlaceholder.Text = DefaultPasswordText;
            txtPasswordPlaceholder.Foreground = Brushes.Gray;
        }

        private void TextBox_GotFocus(object sender, RoutedEventArgs e)
        {
            TextBox textBox = (TextBox)sender;
            if (textBox.Text == DefaultUsernameText)
            {
                textBox.Text = "";
                textBox.Foreground = Brushes.Black;
            }
        }

        private void TextBox_LostFocus(object sender, RoutedEventArgs e)
        {
            TextBox textBox = (TextBox)sender;
            if (string.IsNullOrWhiteSpace(textBox.Text))
            {
                textBox.Text = DefaultUsernameText;
                textBox.Foreground = Brushes.Gray;
            }
        }

        private void PasswordPlaceholder_GotFocus(object sender, RoutedEventArgs e)
        {
            txtPasswordPlaceholder.Visibility = Visibility.Collapsed;
            txtPassword.Visibility = Visibility.Visible;
            txtPassword.Focus();
        }

        private void PasswordBox_LostFocus(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(txtPassword.Password))
            {
                txtPassword.Visibility = Visibility.Collapsed;
                txtPasswordPlaceholder.Visibility = Visibility.Visible;
            }
        }

        private void LoginButton_Click(object sender, RoutedEventArgs e)
        {
            string username = txtUsername.Text;
            string password = txtPassword.Password;

            if (username == "admin" && password == "123")
            {
                MessageBox.Show("Login Successful!", "Success", MessageBoxButton.OK, MessageBoxImage.Information);

                // الانتقال إلى Home Page
                Homepage homePage = new Homepage();
                this.NavigationService.Navigate(homePage);
            }
            else
            {
                MessageBox.Show("Invalid Username or Password", "Login Failed", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }        
    }
}