using System.Diagnostics;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Parking.Application.GateServices;
using Parking.Application.ManagementServices;
using Parking.Application.ServiceContracts;
using Parking.Domain.Patterns;
using Parking.Domain.Repositories;
using Parking.Infrastructure.Logging;
using Parking.Infrastructure.Persistence;
using Parking.WinForms.Bootstrap;
using Parking.WinForms.GateUI;
// Lưu ý: trong namespace Parking.*, tên "Application" trỏ tới namespace Parking.Application,
// nên lớp WinForms phải viết đầy đủ là System.Windows.Forms.Application.
using WinFormsApp = System.Windows.Forms.Application;

namespace Parking.WinForms;

internal static class Program
{
    /// <summary>Luồng STA, KHÔNG dùng async Main trước Application.Run (Mục 8.1).</summary>
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        WinFormsApp.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        WinFormsApp.ThreadException += (_, e) => ShowFatal(e.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, e) => ShowFatal(e.ExceptionObject as Exception);

        try
        {
            Run();
        }
        catch (Exception ex)
        {
            ShowFatal(ex);
        }
    }

    private static void Run()
    {
        var config = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: false)
            .Build();

        // Đường dẫn tương đối Data/parking.db cạnh tệp .exe
        var rawConn = config.GetConnectionString("DefaultConnection")
            ?? "Data Source=Data/parking.db;Foreign Keys=True;";
        var connBuilder = new SqliteConnectionStringBuilder(rawConn);
        if (!Path.IsPathRooted(connBuilder.DataSource))
            connBuilder.DataSource = Path.Combine(AppContext.BaseDirectory, connBuilder.DataSource);
        Directory.CreateDirectory(Path.GetDirectoryName(connBuilder.DataSource)!);

        double staffDiscountRate = config.GetValue<double>("ParkingOptions:StaffDiscountRate", 0.2);
        double studentDiscountRate = config.GetValue<double>("ParkingOptions:StudentDiscountRate", 0.1);
        long weekendFlatRate = config.GetValue<long>("ParkingOptions:WeekendFlatRate", 0L);
        double overloadThreshold = config.GetValue<double>("ParkingOptions:OverloadThreshold", 0.90);
        string[] lotIds = config.GetSection("ParkingOptions:LotIds").Get<string[]>() ?? new[] { "B01", "B02", "B03" };
        string defaultLot = config.GetValue<string>("ParkingOptions:DefaultGateLotId") ?? lotIds.FirstOrDefault() ?? "B01";
        string? capacityLogPath = config.GetValue<string>("ParkingOptions:CapacityLogPath");

        var services = new ServiceCollection();
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton(new ParkingUiOptions(lotIds, defaultLot));

        var currentUser = new CurrentUserContext();
        services.AddSingleton(currentUser);               // AuthService nhận lớp này để gọi SetUser
        services.AddSingleton<ICurrentUser>(currentUser); // các service khác chỉ đọc

        // TV1: Observer
        services.AddSingleton<ICapacityNotifier, CapacityNotifier>();
        services.AddSingleton(new OverloadAlertObserver(overloadThreshold));

        services.AddDbContext<AppDbContext>(opt => opt.UseSqlite(connBuilder.ToString()));

        // Repositories & UnitOfWork (Infrastructure cài đặt giao diện của Domain — DIP)
        services.AddScoped<IUnitOfWork, EfUnitOfWork>();
        services.AddScoped<ISessionRepository, SqliteSessionRepository>();
        services.AddScoped<ICardRepository, SqliteCardRepository>();
        services.AddScoped<ILotRepository, SqliteLotRepository>();
        services.AddScoped<IPolicyRepository, SqlitePolicyRepository>();
        services.AddScoped<IEmployeeRepository, SqliteEmployeeRepository>();

        // TV2: Strategy (Tính phí) bọc bởi chuỗi Decorator: StudentDiscount(StaffDiscount(chiến lược gốc))
        // Chiến lược gốc: TimeSlotPricingStrategy; đặt ParkingOptions:WeekendFlatRate > 0 để dùng lớp mở rộng
        // WeekendFlatPricingStrategy (đồng giá cuối tuần) — không sửa GateService hay Decorator.
        services.AddScoped<TimeSlotPricingStrategy>();
        services.AddScoped<IPricingStrategy>(sp =>
        {
            IPricingStrategy core = weekendFlatRate > 0
                ? new WeekendFlatPricingStrategy(weekendFlatRate)
                : sp.GetRequiredService<TimeSlotPricingStrategy>();
            return new StudentDiscountDecorator(
                new StaffDiscountDecorator(core, staffDiscountRate), studentDiscountRate);
        });

        // TV2: Strategy (Thanh toán) + Resolver
        services.AddScoped<IPaymentMethod, CashPayment>();
        services.AddScoped<IPaymentMethod, CardBalancePayment>();
        services.AddScoped<IPaymentMethod, QrTransferPayment>();
        services.AddScoped<IPaymentMethod, EWalletPayment>(); // Mở rộng OCP (TV2): thêm 1 dòng, GateService không đổi
        services.AddScoped<IPaymentMethod, BankCardPayment>(); // Mở rộng OCP (TV2, demo): thẻ ngân hàng qua POS
        services.AddScoped<IPaymentMethodResolver, PaymentMethodResolver>();

        // ISP: một CardService phục vụ 2 giao diện; một PolicyService phục vụ 2 giao diện
        services.AddScoped<CardService>();
        services.AddScoped<IGateCardOperations>(sp => sp.GetRequiredService<CardService>());
        services.AddScoped<ICardManagementService>(sp => sp.GetRequiredService<CardService>());

        services.AddScoped<PolicyService>();
        services.AddScoped<IPolicyProvider>(sp => sp.GetRequiredService<PolicyService>());
        services.AddScoped<IPolicyService>(sp => sp.GetRequiredService<PolicyService>());

        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IGateService, GateService>();
        services.AddScoped<IReportService, ReportService>();

        using var serviceProvider = services.BuildServiceProvider();

        // Đăng ký OverloadAlertObserver TRƯỚC khi FrmMain đăng ký CapacityDisplayBoard
        var notifier = serviceProvider.GetRequiredService<ICapacityNotifier>();
        notifier.Subscribe(serviceProvider.GetRequiredService<OverloadAlertObserver>());

        // Mở rộng OCP (TV1): ghi nhật ký biến động chỗ trống ra tệp — thêm 1 dòng Subscribe
        if (!string.IsNullOrWhiteSpace(capacityLogPath))
            notifier.Subscribe(new CapacityLogFileObserver(Path.Combine(AppContext.BaseDirectory, capacityLogPath)));

        // Khởi tạo CSDL đồng bộ trước Application.Run() để giữ luồng STA
        using (var initScope = serviceProvider.CreateScope())
        {
            var db = initScope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.Database.EnsureCreated();
            DataSeeder.Seed(db);
        }

        using (var login = new FrmLogin(serviceProvider))
        {
            if (login.ShowDialog() != DialogResult.OK)
                return;
        }

        WinFormsApp.Run(new FrmMain(serviceProvider));
    }

    private static void ShowFatal(Exception? ex)
    {
        Trace.WriteLine(ex);
        MessageBox.Show(
            "Ứng dụng gặp lỗi không mong muốn và cần đóng thao tác hiện tại.\n" +
            "Nếu vừa đổi cấu trúc dữ liệu, hãy xóa tệp Data\\parking.db cạnh ParkingApp.exe rồi mở lại.",
            "Lỗi hệ thống", MessageBoxButtons.OK, MessageBoxIcon.Error);
    }
}
