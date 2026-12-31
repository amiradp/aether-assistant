using System.Globalization;
using Assistant.Application;
using Assistant.Domain;
using Assistant.Infrastructure;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Notifications;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;

namespace Assistant.App;

public sealed class MainWindow : Window
{
    private readonly string dataDirectory;
    private readonly string databasePath;
    private readonly CoreService service;
    private readonly SqliteCoreStore store;
    private readonly DispatcherTimer reminderTimer = new() { Interval = TimeSpan.FromSeconds(5) };
    private ReminderScheduler? scheduler;
    private bool checkingReminders;
    private readonly TextBlock status = new() { TextWrapping = TextWrapping.Wrap };
    private readonly TextBox zone = Input("Asia/Tehran", 180);
    private readonly TextBox taskTitle = Input("عنوان وظیفه", 240, true);
    private readonly TextBox eventTitle = Input("عنوان رویداد", 200, true);
    private readonly TextBox eventStart = Input(DateTime.Now.ToString("yyyy-MM-dd 09:00"), 160);
    private readonly TextBox eventEnd = Input(DateTime.Now.ToString("yyyy-MM-dd 10:00"), 160);
    private readonly CheckBox allDay = new() { Content = "تمام‌روز", VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBox reminderTitle = Input("عنوان یادآور", 200, true);
    private readonly TextBox reminderTime = Input(DateTime.Now.ToString("yyyy-MM-dd 09:00"), 160);
    private readonly ComboBox frequency = new() { ItemsSource = new[] { "یک‌بار", "روزانه", "هفتگی" }, SelectedIndex = 0, Width = 120 };
    private readonly TextBox restorePath = Input("مسیر فایل پشتیبان", 420, true);
    private readonly ListBox tasks = new() { Height = 130 };
    private readonly ListBox events = new() { Height = 130 };
    private readonly ListBox reminders = new() { Height = 130 };

    public MainWindow()
    {
        Title = "Aether — نسخه آزمایشی";
        Width = 1100;
        Height = 850;
        MinWidth = 650;
        MinHeight = 550;
        var configuredDirectory = Environment.GetEnvironmentVariable("AETHER_DATA_DIR");
        dataDirectory = string.IsNullOrWhiteSpace(configuredDirectory)
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Aether")
            : Path.GetFullPath(configuredDirectory);
        databasePath = Path.Combine(dataDirectory, "aether.db");
        store = new SqliteCoreStore(databasePath);
        service = new CoreService(store);
        Content = CreateContent();
        var notifications = new WindowNotificationManager(this) { Position = NotificationPosition.TopRight, MaxItems = 5 };
        scheduler = new ReminderScheduler(store, reminder =>
        {
            notifications.Show(new Notification("یادآور Aether", reminder.Title, NotificationType.Information, TimeSpan.FromSeconds(15)));
            return Task.CompletedTask;
        });
        reminderTimer.Tick += async (_, _) => await CheckRemindersAsync();
        Closed += (_, _) => reminderTimer.Stop();
        Opened += async (_, _) => await RunAsync(async () =>
        {
            Directory.CreateDirectory(dataDirectory);
            await store.InitializeAsync();
            await RefreshAsync();
            status.Text = $"داده‌های محلی: {databasePath}";
            await CheckRemindersAsync();
            reminderTimer.Start();
        });
    }

    private Control CreateContent()
    {
        var content = new StackPanel { Margin = new Thickness(22), Spacing = 10, FlowDirection = FlowDirection.RightToLeft };
        content.Children.Add(new TextBlock { Text = "Aether", FontSize = 30, FontWeight = FontWeight.Bold });
        content.Children.Add(new TextBlock { Text = "اعلان یادآورها در همین پنجره و هنگام باز بودن برنامه نمایش داده می‌شود.", TextWrapping = TextWrapping.Wrap });
        content.Children.Add(Row(new TextBlock { Text = "منطقه زمانی IANA:", VerticalAlignment = VerticalAlignment.Center }, zone, Action("به‌روزرسانی فهرست", RefreshAsync)));

        content.Children.Add(Heading("وظایف"));
        content.Children.Add(Row(taskTitle, Action("افزودن وظیفه", AddTaskAsync), Action("تکمیل انتخاب‌شده", CompleteTaskAsync), Action("لغو انتخاب‌شده", CancelTaskAsync)));
        content.Children.Add(tasks);

        content.Children.Add(Heading("رویدادها"));
        content.Children.Add(new TextBlock { Text = "زمان‌دار: yyyy-MM-dd HH:mm؛ تمام‌روز: yyyy-MM-dd. تاریخ پایان تمام‌روز انحصاری است.", TextWrapping = TextWrapping.Wrap });
        content.Children.Add(Row(eventTitle, eventStart, eventEnd, allDay, Action("افزودن رویداد", AddEventAsync), Action("لغو انتخاب‌شده", CancelEventAsync)));
        content.Children.Add(events);

        content.Children.Add(Heading("یادآورها"));
        content.Children.Add(new TextBlock { Text = "زمان محلی: yyyy-MM-dd HH:mm. یادآور تکرارشونده پس از اعلان برای نوبت بعد تنظیم می‌شود.", TextWrapping = TextWrapping.Wrap });
        content.Children.Add(Row(reminderTitle, reminderTime, frequency, Action("افزودن یادآور", AddReminderAsync), Action("تکمیل نوبت", CompleteReminderAsync), Action("لغو انتخاب‌شده", CancelReminderAsync)));
        content.Children.Add(reminders);

        content.Children.Add(Heading("پشتیبان و بازیابی"));
        content.Children.Add(new TextBlock { Text = "بازیابی در فایل جدید انجام می‌شود و داده فعال را جایگزین نمی‌کند؛ فایل‌های پشتیبان رمزگذاری نشده‌اند.", TextWrapping = TextWrapping.Wrap });
        content.Children.Add(Row(Action("ساخت پشتیبان", BackupAsync), restorePath, Action("بازیابی در فایل جدید", RestoreAsync)));
        content.Children.Add(status);
        return new ScrollViewer { Content = content, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled };
    }

    private async Task AddTaskAsync()
    {
        await service.CreateTaskAsync(Text(taskTitle));
        taskTitle.Text = "";
        await RefreshAsync();
    }

    private async Task CompleteTaskAsync() { await service.CompleteTaskAsync(Selected(tasks)); await RefreshAsync(); }
    private async Task CancelTaskAsync() { await service.CancelTaskAsync(Selected(tasks)); await RefreshAsync(); }

    private async Task AddEventAsync()
    {
        var timeZone = Text(zone);
        if (allDay.IsChecked == true)
            await service.CreateAllDayEventAsync(Text(eventTitle), Date(eventStart), Date(eventEnd), timeZone);
        else
            await service.CreateEventAsync(Text(eventTitle), LocalTime.Resolve(DateTimeInput(eventStart), timeZone), LocalTime.Resolve(DateTimeInput(eventEnd), timeZone), timeZone);
        eventTitle.Text = "";
        await RefreshAsync();
    }

    private async Task CancelEventAsync() { await service.CancelEventAsync(Selected(events)); await RefreshAsync(); }

    private async Task AddReminderAsync()
    {
        var local = DateTimeInput(reminderTime);
        var timeZone = Text(zone);
        if (frequency.SelectedIndex == 0)
            await service.CreateReminderAsync(Text(reminderTitle), LocalTime.Resolve(local, timeZone), timeZone);
        else
            await service.CreateRecurringReminderAsync(Text(reminderTitle), DateOnly.FromDateTime(local), TimeOnly.FromDateTime(local), timeZone, frequency.SelectedIndex == 1 ? "daily" : "weekly");
        reminderTitle.Text = "";
        await RefreshAsync();
    }

    private async Task CompleteReminderAsync() { await service.CompleteReminderOccurrenceAsync(Selected(reminders)); await RefreshAsync(); }
    private async Task CancelReminderAsync() { await service.CancelReminderAsync(Selected(reminders)); await RefreshAsync(); }

    private async Task CheckRemindersAsync()
    {
        if (checkingReminders || scheduler is null) return;
        checkingReminders = true;
        try
        {
            if (await scheduler.ProcessDueAsync() > 0) await RefreshAsync();
        }
        catch (Exception exception) { status.Text = $"خطا در اعلان یادآور؛ دوباره تلاش می‌شود: {exception.Message}"; }
        finally { checkingReminders = false; }
    }

    private Task BackupAsync()
    {
        var backupDirectory = Path.Combine(dataDirectory, "Backups");
        Directory.CreateDirectory(backupDirectory);
        var path = Path.Combine(backupDirectory, $"aether-{DateTime.UtcNow:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}.backup");
        new SqliteDatabaseBackup().CreateBackup(databasePath, path);
        restorePath.Text = path;
        status.Text = $"پشتیبان ساخته شد: {path}";
        return Task.CompletedTask;
    }

    private Task RestoreAsync()
    {
        var path = Path.Combine(dataDirectory, $"restored-{DateTime.UtcNow:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}.db");
        new SqliteDatabaseBackup().RestoreToNewDatabase(Text(restorePath), path);
        status.Text = $"داده در فایل جدید بازیابی شد؛ فایل فعال تغییر نکرد: {path}";
        return Task.CompletedTask;
    }

    private async Task RefreshAsync()
    {
        tasks.ItemsSource = (await service.GetTasksAsync()).Select(item => new Entry(item.Id, $"{item.Title} — {item.Status}")).ToArray();
        events.ItemsSource = (await service.GetEventsAsync()).Select(item => new Entry(item.Id,
            item.IsAllDay ? $"{item.Title} — {item.AllDayStartDate:yyyy-MM-dd} تا {item.AllDayEndDateExclusive:yyyy-MM-dd} (پایان انحصاری) — {item.Status}" : $"{item.Title} — {Display(item.StartAtUtc, item.TimeZone)} تا {Display(item.EndAtUtc, item.TimeZone)} — {item.Status}")).ToArray();
        reminders.ItemsSource = (await service.GetPendingRemindersAsync()).Select(item => new Entry(item.Id,
            $"{item.Title} — {Display(item.DueAtUtc, item.TimeZone)} — {item.Recurrence?.Frequency ?? "once"} — {item.Status}" )).ToArray();
    }

    private static string Display(DateTimeOffset instant, string timeZone) => $"{TimeZoneInfo.ConvertTime(instant, TimeZoneInfo.FindSystemTimeZoneById(timeZone)):yyyy-MM-dd HH:mm} ({timeZone})";
    private static string Text(TextBox box) => box.Text?.Trim() ?? "";
    private static DateOnly Date(TextBox box) => DateOnly.ParseExact(Text(box), "yyyy-MM-dd", CultureInfo.InvariantCulture);
    private static DateTime DateTimeInput(TextBox box) => DateTime.ParseExact(Text(box), "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
    private static Guid Selected(ListBox list) => list.SelectedItem is Entry item ? item.Id : throw new InvalidOperationException("ابتدا یک مورد را انتخاب کنید.");
    private static TextBlock Heading(string text) => new() { Text = text, FontSize = 20, FontWeight = FontWeight.SemiBold, Margin = new Thickness(0, 10, 0, 0) };
    private static TextBox Input(string value, double width, bool watermark = false) => new() { Width = width, Text = watermark ? "" : value, PlaceholderText = watermark ? value : null, FlowDirection = FlowDirection.LeftToRight };
    private static WrapPanel Row(params Control[] controls)
    {
        var row = new WrapPanel { Orientation = Orientation.Horizontal };
        foreach (var control in controls) { control.Margin = new Thickness(4); row.Children.Add(control); }
        return row;
    }

    private Button Action(string text, Func<Task> operation)
    {
        var button = new Button { Content = text };
        button.Click += async (_, _) => await RunAsync(operation);
        return button;
    }

    private async Task RunAsync(Func<Task> operation)
    {
        try { await operation(); }
        catch (Exception exception) { status.Text = $"خطا: {exception.Message}"; }
    }

    private sealed record Entry(Guid Id, string Label) { public override string ToString() => Label; }
}
