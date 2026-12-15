using MyBackend.Modules.Calendar.Domain;
using MyBackend.Modules.Calendar.Domain.Ports;

namespace MyBackend.Modules.Calendar.Infrastructure;

/// <summary>
/// Deterministic mock economic calendar for development and demos. Events are
/// generated relative to "today" so the current and next week always contain
/// events for every supported currency, a mix of impacts, forecast/previous
/// values and a few past events with actuals. Replace with a real feed adapter;
/// nothing outside infrastructure knows this is a mock.
/// </summary>
public sealed class InMemoryEconomicEventProvider : IEconomicEventProvider
{
    private readonly TimeProvider _clock;

    public InMemoryEconomicEventProvider(TimeProvider clock)
    {
        _clock = clock;
    }

    public Task<IReadOnlyList<EconomicEvent>> GetEventsAsync(CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(_clock.GetUtcNow().UtcDateTime);

        var events = Templates
            .Select((template, index) =>
            {
                var start = new DateTimeOffset(
                    today.Year,
                    today.Month,
                    today.Day,
                    template.HourUtc,
                    template.MinuteUtc,
                    0,
                    TimeSpan.Zero).AddDays(template.DayOffset);

                return new EconomicEvent(
                    $"econ-{index + 1:D2}",
                    start,
                    template.Currency,
                    template.Country,
                    new LocalizedText(template.TitleEn, template.TitleEs),
                    template.Impact,
                    template.Forecast,
                    template.Previous,
                    template.Actual,
                    template.Unit,
                    template.ActualOutcome,
                    template.Period);
            })
            .ToList();

        return Task.FromResult<IReadOnlyList<EconomicEvent>>(events);
    }

    private sealed record Template(
        string Currency,
        string Country,
        string TitleEn,
        string TitleEs,
        EconomicImpact Impact,
        string? Forecast,
        string? Previous,
        string? Unit,
        int DayOffset,
        int HourUtc,
        int MinuteUtc,
        string? Actual = null,
        CalendarActualOutcome ActualOutcome = CalendarActualOutcome.None,
        string? Period = null);

    private static readonly Template[] Templates =
    {
        // United States
        new("USD", "United States", "CPI m/m", "IPC intermensual", EconomicImpact.High, "0.3%", "0.2%", "%", 0, 13, 30, null, CalendarActualOutcome.None, "Jan"),
        new("USD", "United States", "Initial Jobless Claims", "Solicitudes iniciales de desempleo", EconomicImpact.Medium, "221K", "218K", "K", 2, 13, 30, null, CalendarActualOutcome.None, "Weekly"),
        new("USD", "United States", "Nonfarm Payrolls", "Nominas no agricolas", EconomicImpact.High, "180K", "175K", "K", 3, 13, 30, null, CalendarActualOutcome.None, "Jan"),
        new("USD", "United States", "ISM Manufacturing PMI", "PMI manufacturero ISM", EconomicImpact.Medium, "48.5", "47.9", null, 6, 15, 0, null, CalendarActualOutcome.None, "Feb"),
        new("USD", "United States", "FOMC Minutes", "Minutas del FOMC", EconomicImpact.High, null, null, null, 9, 19, 0),
        new("USD", "United States", "Consumer Sentiment", "Confianza del consumidor", EconomicImpact.Low, "68.0", "67.5", null, -2, 15, 0, "69.2", CalendarActualOutcome.Positive, "Feb"),

        // Euro area
        new("EUR", "Euro Area", "ECB Deposit Rate", "Tasa de deposito del BCE", EconomicImpact.High, "3.25%", "3.50%", "%", 0, 12, 15),
        new("EUR", "Euro Area", "CPI Flash Estimate", "Estimacion preliminar del IPC", EconomicImpact.High, "2.4%", "2.3%", "%", 1, 10, 0, null, CalendarActualOutcome.None, "Feb"),
        new("EUR", "Germany", "German Ifo Business Climate", "Clima empresarial aleman Ifo", EconomicImpact.Medium, "87.0", "86.5", null, 4, 9, 0),
        new("EUR", "Euro Area", "GDP Growth (QoQ)", "Crecimiento del PIB (trimestral)", EconomicImpact.Medium, "0.2%", "0.1%", "%", 7, 10, 0, null, CalendarActualOutcome.None, "Q4"),
        new("EUR", "Euro Area", "Industrial Production (MoM)", "Produccion industrial (mensual)", EconomicImpact.Medium, "-0.2%", "0.1%", "%", -1, 9, 0, "-0.1%", CalendarActualOutcome.Positive, "Dec"),

        // United Kingdom
        new("GBP", "United Kingdom", "GDP Growth (MoM)", "Crecimiento del PIB (mensual)", EconomicImpact.Medium, "0.2%", "0.1%", "%", 1, 7, 0, null, CalendarActualOutcome.None, "Dec"),
        new("GBP", "United Kingdom", "CPI (YoY)", "IPC (interanual)", EconomicImpact.High, "3.1%", "3.0%", "%", 5, 7, 0, null, CalendarActualOutcome.None, "Jan"),
        new("GBP", "United Kingdom", "BoE Bank Rate", "Tasa del Banco de Inglaterra", EconomicImpact.High, "4.75%", "5.00%", "%", 10, 12, 0),
        new("GBP", "United Kingdom", "Retail Sales (MoM)", "Ventas minoristas (mensual)", EconomicImpact.Low, "0.3%", "0.0%", "%", 12, 7, 0, null, CalendarActualOutcome.None, "Jan"),
        new("GBP", "United Kingdom", "Unemployment Rate", "Tasa de desempleo", EconomicImpact.Medium, "4.3%", "4.2%", "%", -3, 7, 0, "4.2%", CalendarActualOutcome.Positive, "Dec"),

        // Japan
        new("JPY", "Japan", "BoJ Policy Statement", "Declaracion de politica del BoJ", EconomicImpact.High, null, null, null, 2, 3, 0),
        new("JPY", "Japan", "Tokyo Core CPI", "IPC subyacente de Tokio", EconomicImpact.Medium, "2.0%", "1.9%", "%", 4, 23, 30, null, CalendarActualOutcome.None, "Feb"),
        new("JPY", "Japan", "Tankan Large Manufacturers Index", "Indice Tankan de grandes manufactureras", EconomicImpact.Medium, "13", "12", null, 8, 23, 50, null, CalendarActualOutcome.None, "Q1"),
        new("JPY", "Japan", "Retail Sales (YoY)", "Ventas minoristas (interanual)", EconomicImpact.Low, "1.5%", "1.2%", "%", -2, 23, 50, "1.8%", CalendarActualOutcome.Positive, "Jan"),

        // Australia
        new("AUD", "Australia", "Retail Sales (MoM)", "Ventas minoristas (mensual)", EconomicImpact.Low, "0.4%", "0.3%", "%", 1, 0, 30, null, CalendarActualOutcome.None, "Jan"),
        new("AUD", "Australia", "RBA Cash Rate", "Tasa de efectivo del RBA", EconomicImpact.High, "4.35%", "4.35%", "%", 6, 3, 30),
        new("AUD", "Australia", "Employment Change", "Cambio en el empleo", EconomicImpact.Medium, "25.0K", "20.0K", "K", 11, 0, 30, null, CalendarActualOutcome.None, "Jan"),
        new("AUD", "Australia", "Trade Balance", "Balanza comercial", EconomicImpact.Medium, "A$5.0B", "A$4.5B", "B", -1, 0, 30, "A$5.6B", CalendarActualOutcome.Positive, "Dec"),

        // Canada
        new("CAD", "Canada", "Employment Change", "Cambio en el empleo", EconomicImpact.High, "25.0K", "18.0K", "K", 0, 13, 30, null, CalendarActualOutcome.None, "Jan"),
        new("CAD", "Canada", "CPI m/m", "IPC intermensual", EconomicImpact.High, "0.2%", "0.1%", "%", 3, 13, 30, null, CalendarActualOutcome.None, "Jan"),
        new("CAD", "Canada", "BoC Rate Decision", "Decision de tasas del BoC", EconomicImpact.High, "3.25%", "3.25%", "%", 8, 14, 0),
        new("CAD", "Canada", "Retail Sales (MoM)", "Ventas minoristas (mensual)", EconomicImpact.Medium, "0.5%", "0.2%", "%", 12, 13, 30, null, CalendarActualOutcome.None, "Dec"),
        new("CAD", "Canada", "Housing Starts", "Inicios de vivienda", EconomicImpact.Low, "250K", "245K", "K", -3, 13, 15, "255K", CalendarActualOutcome.Positive, "Jan"),

        // Switzerland
        new("CHF", "Switzerland", "SNB Policy Rate", "Tasa de politica del SNB", EconomicImpact.High, "1.00%", "1.00%", "%", 2, 8, 30),
        new("CHF", "Switzerland", "CPI (MoM)", "IPC (mensual)", EconomicImpact.Medium, "0.1%", "0.0%", "%", 5, 7, 30, null, CalendarActualOutcome.None, "Jan"),
        new("CHF", "Switzerland", "KOF Economic Barometer", "Barometro economico KOF", EconomicImpact.Low, "101.0", "100.5", null, 9, 8, 0),
        new("CHF", "Switzerland", "Trade Balance", "Balanza comercial", EconomicImpact.Low, "CHF 4.0B", "CHF 3.8B", "B", -2, 6, 0, "CHF 4.3B", CalendarActualOutcome.Positive, "Dec"),

        // China
        new("CNY", "China", "Manufacturing PMI", "PMI manufacturero", EconomicImpact.Medium, "50.2", "49.8", null, 0, 1, 30, null, CalendarActualOutcome.None, "Jan"),
        new("CNY", "China", "Trade Balance", "Balanza comercial", EconomicImpact.High, "$75.0B", "$68.0B", "B", 3, 2, 0, null, CalendarActualOutcome.None, "Jan"),
        new("CNY", "China", "GDP Growth (YoY)", "Crecimiento del PIB (interanual)", EconomicImpact.High, "4.8%", "4.6%", "%", 7, 2, 0, null, CalendarActualOutcome.None, "Q4"),
        new("CNY", "China", "CPI (YoY)", "IPC (interanual)", EconomicImpact.Low, "0.4%", "0.3%", "%", 11, 1, 30, null, CalendarActualOutcome.None, "Jan"),
        new("CNY", "China", "Industrial Production (YoY)", "Produccion industrial (interanual)", EconomicImpact.Medium, "5.2%", "5.0%", "%", -1, 2, 0, "5.4%", CalendarActualOutcome.Positive, "Dec"),

        // Global
        new("GLOBAL", "Global", "OPEC Monthly Report", "Informe mensual de la OPEP", EconomicImpact.Medium, null, null, null, 1, 11, 0),
        new("GLOBAL", "Global", "G20 Finance Ministers Meeting", "Reunion de ministros de finanzas del G20", EconomicImpact.Low, null, null, null, 5, 9, 0),
        new("GLOBAL", "Global", "World Economic Outlook", "Perspectivas de la economia mundial", EconomicImpact.Medium, null, null, null, 10, 14, 0),
        new("GLOBAL", "Global", "Global Climate Summit", "Cumbre climatica global", EconomicImpact.Low, null, null, null, 13, 8, 0),
        new("GLOBAL", "Global", "IMF Global Financial Stability Report", "Informe de estabilidad financiera global del FMI", EconomicImpact.Low, null, null, null, -3, 15, 0),
    };
}
