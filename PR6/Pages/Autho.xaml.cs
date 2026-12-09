using PR6.models;
using PR6.services;
using System;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace PR6.Pages
{
    public partial class Autho : Page
    {
        private static int failedAttempts;
        private static int lockoutLevel;
        private static DateTime lockoutEnd;
        private DispatcherTimer lockTimer;
        private static string currentCaptcha;

        public Autho()
        {
            InitializeComponent();
            if (lockTimer == null)
            {
                lockTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
                lockTimer.Tick += LockTimer_Tick;
            }
            UpdateLockoutState();
        }

        private string PasswordValue { get { return cbShowPassword.IsChecked == true ? tbPasswordVisible.Text : pbPassword.Password; } }

        private void PasswordBox_PasswordChanged(object sender, RoutedEventArgs e)
        {
            if (cbShowPassword.IsChecked != true) tbPasswordVisible.Text = pbPassword.Password;
        }

        private void VisiblePassword_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (cbShowPassword != null && cbShowPassword.IsChecked == true && pbPassword != null && pbPassword.Password != tbPasswordVisible.Text)
                pbPassword.Password = tbPasswordVisible.Text;
        }

        private void ShowPassword_Checked(object sender, RoutedEventArgs e)
        {
            tbPasswordVisible.Text = pbPassword.Password;
            pbPassword.Visibility = Visibility.Collapsed;
            tbPasswordVisible.Visibility = Visibility.Visible;
            tbPasswordVisible.Focus();
            tbPasswordVisible.CaretIndex = tbPasswordVisible.Text.Length;
        }

        private void ShowPassword_Unchecked(object sender, RoutedEventArgs e)
        {
            pbPassword.Password = tbPasswordVisible.Text;
            tbPasswordVisible.Visibility = Visibility.Collapsed;
            pbPassword.Visibility = Visibility.Visible;
        }

        private void btnEnterGuest_Click(object sender, RoutedEventArgs e)
        {
            if (IsLocked()) return;
            if (!IsWorkingTime())
            {
                Audit("Гость", false, "Попытка входа в нерабочее время");
                MessageBox.Show("Доступ запрещен. Рабочее время системы: с 10:00 до 19:00", "Доступ запрещен", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            NavigationService.Navigate(new Client(null, null));
        }

        private bool IsWorkingTime()
        {
            TimeSpan now = DateTime.Now.TimeOfDay;
            return now >= new TimeSpan(10, 0, 0) && now <= new TimeSpan(19, 0, 0);
        }

        private void GenerateCaptcha()
        {
            currentCaptcha = CaptchaGenerator.GenerateCaptchaText(6);
            tblCaptcha.Text = currentCaptcha;
            tblCaptcha.TextDecorations = TextDecorations.Strikethrough;
            tblCaptcha.Visibility = Visibility.Visible;
            tbCaptcha.Visibility = Visibility.Visible;
            btnRefreshCaptcha.Visibility = Visibility.Visible;
            tbCaptcha.Clear();
        }

        private void RefreshCaptcha_Click(object sender, RoutedEventArgs e) { if (!IsLocked()) GenerateCaptcha(); }

        private void btnEnter_Click(object sender, RoutedEventArgs e)
        {
            if (IsLocked()) return;
            string login = tbLogin.Text.Trim();
            string password = PasswordValue;
            if (string.IsNullOrWhiteSpace(login) || string.IsNullOrEmpty(password))
            {
                MessageBox.Show("Введите логин и пароль."); return;
            }

            bool captchaRequired = failedAttempts > 0;
            if (captchaRequired && !string.Equals(tbCaptcha.Text.Trim(), currentCaptcha, StringComparison.Ordinal))
            {
                RegisterFailure(login, "Неверная CAPTCHA");
                return;
            }

            try
            {
                using (BeverageFactoryEntities1 db = new BeverageFactoryEntities1())
                {
                    string hashedPassword = Hash.HashPassword(password);
                    var user = db.Users.FirstOrDefault(x => x.Login == login && x.PasswordHash == hashedPassword);
                    if (user == null)
                    {
                        RegisterFailure(login, "Неверный логин или пароль");
                        return;
                    }
                    if (!IsWorkingTime())
                    {
                        Audit(login, false, "Попытка входа в нерабочее время");
                        MessageBox.Show("Доступ запрещен. Рабочее время системы: с 10:00 до 19:00", "Доступ запрещен", MessageBoxButton.OK, MessageBoxImage.Warning);
                        return;
                    }
                    Audit(login, true, null);
                    failedAttempts = 0;
                    lockoutLevel = 0;
                    MessageBox.Show("Вы вошли под: " + user.Roles.RoleName);
                    NavigationService.Navigate(new Client(user, user.Roles.RoleName));
                }
            }
            catch (Exception ex) { MessageBox.Show("Ошибка подключения к базе данных: " + ex.Message); }
        }

        private void RegisterFailure(string login, string reason)
        {
            failedAttempts++;
            Audit(login, false, reason);
            pbPassword.Clear(); tbPasswordVisible.Clear(); tbCaptcha.Clear();
            if (failedAttempts >= 3)
            {
                lockoutLevel++;
                int seconds = (int)Math.Min(10 * Math.Pow(2, lockoutLevel - 1), 3600);
                lockoutEnd = DateTime.Now.AddSeconds(seconds);
                failedAttempts = 0;
                SetInputsEnabled(false);
                lockTimer.Start();
                UpdateLockoutState();
            }
            else
            {
                GenerateCaptcha();
                tbAttempts.Text = "Неверные данные. Осталось попыток: " + (3 - failedAttempts);
                MessageBox.Show(reason == "Неверная CAPTCHA" ? "Неверная CAPTCHA. Попробуйте ещё раз." : "Логин или пароль введён неверно.");
            }
        }

        private bool IsLocked()
        {
            if (lockoutEnd > DateTime.Now) { UpdateLockoutState(); return true; }
            return false;
        }

        private void LockTimer_Tick(object sender, EventArgs e) { UpdateLockoutState(); }

        private void UpdateLockoutState()
        {
            int remaining = (int)Math.Ceiling((lockoutEnd - DateTime.Now).TotalSeconds);
            if (remaining > 0)
            {
                SetInputsEnabled(false);
                tbLockout.Text = "Превышено число попыток. Повторный ввод доступен через: " + remaining + " сек.";
                if (!lockTimer.IsEnabled) lockTimer.Start();
            }
            else
            {
                bool lockoutJustEnded = lockoutEnd != DateTime.MinValue;
                lockTimer.Stop(); lockoutEnd = DateTime.MinValue;
                SetInputsEnabled(true); tbLockout.Text = ""; failedAttempts = 0;
                if (lockoutJustEnded)
                {
                    tbAttempts.Text = "Блокировка снята. Попробуйте снова.";
                    GenerateCaptcha();
                }
            }
        }

        private void SetInputsEnabled(bool enabled)
        {
            tbLogin.IsEnabled = enabled; pbPassword.IsEnabled = enabled; tbPasswordVisible.IsEnabled = enabled;
            cbShowPassword.IsEnabled = enabled; tbCaptcha.IsEnabled = enabled; btnEnter.IsEnabled = enabled;
            btnRefreshCaptcha.IsEnabled = enabled;
        }

        private void Audit(string login, bool success, string reason)
        {
            // Таблица LoginHistory подключается в EDMX через Models -> Add New Item -> ADO.NET Entity Data Model.
            // В текущей модели проекта сущность LoginHistory отсутствует, поэтому запись выполняется EF-командой
            // через тот же контекст Database First. Ошибка аудита не должна блокировать авторизацию.
            try
            {
                using (BeverageFactoryEntities1 db = new BeverageFactoryEntities1())
                {
                    db.Database.ExecuteSqlCommand(
                        "INSERT INTO dbo.LoginHistory (UserLogin, AttemptTime, IsSuccess, FailReason) VALUES (@p0, @p1, @p2, @p3)",
                        (object)(login ?? ""), DateTime.Now, success, (object)reason ?? DBNull.Value);
                }
            }
            catch { /* Таблица/модель может требовать обновления на компьютере пользователя. */ }
        }
    }
}
