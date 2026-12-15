using System.Globalization;

namespace MyBackend.Modules.Calendar.Application;

public static class CalendarTitleTranslations
{
    private static readonly Dictionary<string, string> Titles = new(StringComparer.OrdinalIgnoreCase)
    {
        ["CPI m/m"] = "IPC intermensual",
        ["CPI y/y"] = "IPC interanual",
        ["Core CPI m/m"] = "IPC subyacente intermensual",
        ["Core CPI y/y"] = "IPC subyacente interanual",
        ["PPI m/m"] = "IPP intermensual",
        ["PPI y/y"] = "IPP interanual",
        ["GDP Growth Rate QoQ"] = "Tasa de crecimiento del PIB (trimestral)",
        ["GDP Growth Rate YoY"] = "Tasa de crecimiento del PIB (interanual)",
        ["Nonfarm Payrolls"] = "Nóminas no agrícolas",
        ["Unemployment Rate"] = "Tasa de desempleo",
        ["Initial Jobless Claims"] = "Solicitudes iniciales de desempleo",
        ["Retail Sales MoM"] = "Ventas minoristas (mensual)",
        ["Retail Sales YoY"] = "Ventas minoristas (interanual)",
        ["Industrial Production MoM"] = "Producción industrial (mensual)",
        ["Industrial Production YoY"] = "Producción industrial (interanual)",
        ["Manufacturing PMI"] = "PMI manufacturero",
        ["Services PMI"] = "PMI de servicios",
        ["ISM Manufacturing PMI"] = "PMI manufacturero ISM",
        ["Consumer Confidence"] = "Confianza del consumidor",
        ["Trade Balance"] = "Balanza comercial",
        ["Current Account"] = "Cuenta corriente",
        ["Interest Rate Decision"] = "Decisión de tipos de interés",
        ["ECB Interest Rate Decision"] = "Decisión de tipos del BCE",
        ["BoE Interest Rate Decision"] = "Decisión de tipos del BoE",
        ["Fed Interest Rate Decision"] = "Decisión de tipos de la Fed",
        ["BoJ Interest Rate Decision"] = "Decisión de tipos del BoJ",
        ["FOMC Minutes"] = "Minutas del FOMC",
        ["Housing Starts"] = "Inicios de vivienda",
        ["Building Permits"] = "Permisos de construcción",
        ["Employment Change"] = "Cambio en el empleo",
        ["Average Hourly Earnings m/m"] = "Ganancias medias por hora (mensual)",
        ["ADP Employment Change"] = "Cambio de empleo ADP",
        ["Crude Oil Inventories"] = "Inventarios de crudo",
        ["Natural Gas Storage"] = "Almacenamiento de gas natural",
        ["New Home Sales"] = "Ventas de viviendas nuevas",
        ["Existing Home Sales"] = "Ventas de viviendas existentes",
        ["Durable Goods Orders"] = "Pedidos de bienes duraderos",
        ["Factory Orders"] = "Pedidos de fábrica",
        ["ZEW Economic Sentiment"] = "Sentimiento económico ZEW",
        ["Ifo Business Climate"] = "Clima empresarial Ifo",
        ["Consumer Price Index"] = "Índice de precios al consumo",
    };

    public static string? Translate(string? titleEn)
    {
        if (string.IsNullOrWhiteSpace(titleEn))
        {
            return null;
        }

        var key = string.Join(' ', titleEn.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return Titles.TryGetValue(key, out var titleEs) ? titleEs : null;
    }
}
