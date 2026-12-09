using PR6.models;
using System;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace PR6.Pages
{
    public partial class Client : Page
    {
        private readonly Users currentUser;
        private readonly string currentRole;
        private readonly DispatcherTimer workTimer;
        private bool ended;

        public Client(Users user, string role)
        {
            InitializeComponent();
            currentUser = user;
            currentRole = user == null ? "Гость" : (role ?? "Пользователь");
            workTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            workTimer.Tick += WorkTimer_Tick;
            UpdateDashboard();
        }

        private void UpdateDashboard()
        {
            DateTime now = DateTime.Now;
            tbClock.Text = "Текущее время: " + now.ToString("HH:mm:ss");
            if (currentUser == null)
            {
                tbWelcome.Text = "Вы вошли как гость";
                tbUserInfo.Text = "Роль: Гость";
            }
            else
            {
                string fullName = BuildFullName(currentUser);
                if (string.IsNullOrWhiteSpace(fullName)) fullName = currentUser.Login;
                string greeting;
                TimeSpan time = now.TimeOfDay;
                if (time <= new TimeSpan(12, 0, 59)) greeting = "Доброе утро";
                else if (time <= new TimeSpan(17, 0, 59)) greeting = "Добрый день";
                else greeting = "Добрый вечер";
                tbWelcome.Text = greeting + ", " + fullName + "!";
                tbUserInfo.Text = "Роль: " + currentRole;
            }

            DateTime endOfDay = now.Date.AddHours(19);
            TimeSpan remaining = endOfDay - now;
            if (remaining > TimeSpan.Zero)
                tbCountdown.Text = "До конца рабочего дня: " + remaining.ToString(@"hh\:mm\:ss");
            else tbCountdown.Text = "Рабочий день окончен";
        }

        private string BuildFullName(Users user)
        {
            // Поддерживаем распространённые названия полей ФИО в существующей EDM-модели.
            string last = ReadString(user, "LastName", "Surname", "FamilyName", "Фамилия");
            string first = ReadString(user, "FirstName", "Name", "Имя");
            string middle = ReadString(user, "Patronymic", "MiddleName", "Отчество");
            return string.Join(" ", new[] { last, first, middle }.Where(s => !string.IsNullOrWhiteSpace(s)));
        }

        private string ReadString(object instance, params string[] names)
        {
            Type type = instance.GetType();
            foreach (string name in names)
            {
                PropertyInfo property = type.GetProperty(name, BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase);
                if (property != null) return Convert.ToString(property.GetValue(instance, null));
            }
            return null;
        }

        private void Page_Loaded(object sender, RoutedEventArgs e)
        {
            ended = false;
            UpdateDashboard();
            workTimer.Start();
        }

        private void Page_Unloaded(object sender, RoutedEventArgs e) { workTimer.Stop(); }

        private void WorkTimer_Tick(object sender, EventArgs e)
        {
            UpdateDashboard();
            if (!ended && DateTime.Now >= DateTime.Today.AddDays(1).AddHours(-5).AddSeconds(1))
            {
                ended = true;
                workTimer.Stop();
                MessageBox.Show("Рабочий день окончен. Сеанс завершен", "Завершение сеанса", MessageBoxButton.OK, MessageBoxImage.Information);
                if (NavigationService != null) NavigationService.Navigate(new Autho());
            }
        }

        private void btnExit_Click(object sender, RoutedEventArgs e)
        {
            workTimer.Stop();
            if (NavigationService != null) NavigationService.Navigate(new Autho());
        }
    }
}
