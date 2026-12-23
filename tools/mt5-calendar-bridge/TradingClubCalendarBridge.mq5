//+------------------------------------------------------------------+
//|                                     TradingClubCalendarBridge.mq5 |
//|          MetaQuotes calendar -> TradingClub HTTP ingest service |
//+------------------------------------------------------------------+
#property service
#property version   "1.00"
#property description "Streams MetaQuotes economic calendar values to the TradingClub backend."

// Full backend endpoint, for example:
// https://api.example.com/api/calendar/ingest
input string InpBackendUrl       = "http://127.0.0.1:5280/api/calendar/ingest";
input string InpApiKey           = "";
input string InpApiKeyHeader     = "X-Calendar-Api-Key";
input int    InpPollSeconds      = 60;
input int    InpHeartbeatSeconds = 300;
input int    InpInitialPastDays  = 1;
input int    InpInitialFutureDays = 14;
input int    InpMaxBatch         = 100;
input int    InpTimeoutMs        = 10000;
input int    InpMaxRetries       = 4;
input bool   InpLogSamplePayload = true;

ulong g_changeId = 0;
bool g_samplePayloadLogged = false;

//+------------------------------------------------------------------+
//| Service entry point.                                             |
//+------------------------------------------------------------------+
void OnStart()
{
   if(StringLen(InpApiKey) == 0)
   {
      Print("Calendar bridge: InpApiKey is empty. Configure the shared ingest key first.");
      return;
   }

   if(StringLen(InpBackendUrl) == 0)
   {
      Print("Calendar bridge: InpBackendUrl is empty.");
      return;
   }

   // Establish the current change id. A zero id asks MetaQuotes for the
   // current id and does not replay the entire history.
   MqlCalendarValue probeValues[];
   ResetLastError();
   int probe = CalendarValueLast(g_changeId, probeValues);
   if(probe < 0 || (probe == 0 && GetLastError() != 0))
   {
      Print("Calendar bridge: could not read the initial calendar change id. Error ", GetLastError());
      return;
   }

   while(!IsStopped() && !SendHistory())
   {
      Print("Calendar bridge: initial history was not accepted; retrying.");
      Sleep((int)MathMax(10, InpPollSeconds) * 1000);
   }

   if(IsStopped())
   {
      return;
   }

   datetime lastHeartbeat = TimeLocal();

   while(!IsStopped())
   {
      MqlCalendarValue values[];

      // Do not commit the new id until the batch was accepted. On failure the
      // next poll asks for the same changes again.
      ulong pollChangeId = g_changeId;
      ResetLastError();
      int changed = CalendarValueLast(pollChangeId, values);
      int calendarError = GetLastError();
      bool pollFailed = changed < 0 || (changed == 0 && calendarError != 0);
      bool sent = false;

      if(changed > 0)
      {
         if(SendValues(values, (long)pollChangeId))
         {
            g_changeId = pollChangeId;
            sent = true;
         }
      }
      else if(pollFailed)
      {
         Print("Calendar bridge: CalendarValueLast failed. Error ", calendarError);
      }

      if(sent)
      {
         lastHeartbeat = TimeLocal();
      }
      else if(!pollFailed && changed == 0 && TimeLocal() - lastHeartbeat >= (int)MathMax(60, InpHeartbeatSeconds))
      {
         if(SendEmptyBatch((long)g_changeId))
         {
            lastHeartbeat = TimeLocal();
         }
      }

      Sleep((int)MathMax(10, InpPollSeconds) * 1000);
   }
}

//+------------------------------------------------------------------+
//| Initial history window.                                          |
//+------------------------------------------------------------------+
bool SendHistory()
{
   datetime serverNow = TimeTradeServer();
   datetime from = serverNow - (datetime)(MathMax(0, InpInitialPastDays) * 86400);
   datetime to = serverNow + (datetime)(MathMax(0, InpInitialFutureDays) * 86400);

   MqlCalendarValue values[];
   ResetLastError();
   int count = CalendarValueHistory(values, from, to, NULL, NULL);
   if(count < 0 || (count == 0 && GetLastError() != 0))
   {
      Print("Calendar bridge: CalendarValueHistory failed. Error ", GetLastError());
      return false;
   }

   if(count == 0)
   {
      return SendEmptyBatch((long)g_changeId);
   }

   if(SendValues(values, (long)g_changeId))
   {
      Print("Calendar bridge: sent initial history of ", count, " values.");
      return true;
   }

   return false;
}

//+------------------------------------------------------------------+
//| Send a batch of values, splitting large responses.               |
//+------------------------------------------------------------------+
bool SendValues(MqlCalendarValue &values[], long changeId)
{
   int total = ArraySize(values);
   int batchSize = (int)MathMax(1, MathMin(1000, InpMaxBatch));
   int offsetSeconds = ServerGmtOffsetSeconds();
   bool terminalConnected = TerminalInfoInteger(TERMINAL_CONNECTED) != 0;
   bool sentAny = false;

   for(int start = 0; start < total; start += batchSize)
   {
      int end = (int)MathMin(start + batchSize, total);
      string body = "{\"lastChangeId\":" + IntegerToString(changeId)
         + ",\"terminalConnected\":" + (terminalConnected ? "true" : "false")
         + ",\"events\":[";
      bool first = true;

      for(int i = start; i < end; i++)
      {
         string item = BuildEventJson(values[i], changeId, offsetSeconds);
         if(StringLen(item) == 0)
         {
            continue;
         }

         if(!first)
         {
            body += ",";
         }

         body += item;
         first = false;
      }

      body += "]}";

      if(first)
      {
         continue;
      }

      if(!PostJson(body))
      {
         return false;
      }

      sentAny = true;
   }

   // All values may have been skipped (for example unknown events). Still
   // refresh the backend receipt so the feed does not look stale.
   if(!sentAny)
   {
      return SendEmptyBatch(changeId);
   }

   return true;
}

bool SendEmptyBatch(long changeId)
{
   bool terminalConnected = TerminalInfoInteger(TERMINAL_CONNECTED) != 0;
   string body = "{\"lastChangeId\":" + IntegerToString(changeId)
      + ",\"terminalConnected\":" + (terminalConnected ? "true" : "false")
      + ",\"events\":[]}";
   return PostJson(body);
}

//+------------------------------------------------------------------+
//| Convert one MetaQuotes value into the backend ingest contract.   |
//+------------------------------------------------------------------+
string BuildEventJson(MqlCalendarValue &value, long changeId, int offsetSeconds)
{
   MqlCalendarEvent event;
   if(!CalendarEventById(value.event_id, event))
   {
      Print("Calendar bridge: unknown event id ", IntegerToString((long)value.event_id), ". Skipping value.");
      return "";
   }

   MqlCalendarCountry country;
   if(!CalendarCountryById(event.country_id, country))
   {
      Print("Calendar bridge: unknown country for event ", IntegerToString((long)value.event_id), ". Skipping value.");
      return "";
   }

   int roundedOffset = RoundToQuarterHour(offsetSeconds);
   string json = "{";
   json += "\"sourceEventId\":" + IntegerToString((long)value.event_id);
   json += ",\"sourceValueId\":" + IntegerToString((long)value.id);
   json += ",\"startsAtUtc\":\"" + IsoUtc(value.time, offsetSeconds) + "\"";
   json += ",\"startsAtServer\":\"" + IsoServerLocal(value.time) + "\"";
   json += ",\"serverGmtOffsetSecondsAtSend\":" + IntegerToString(roundedOffset);
   json += ",\"country\":\"" + JsonEscape(country.name) + "\"";
   json += ",\"currency\":\"" + JsonEscape(country.currency) + "\"";
   json += ",\"titleEn\":\"" + JsonEscape(event.name) + "\"";
   json += ",\"titleEs\":null";
   json += ",\"impact\":\"" + ImportanceName(event.importance) + "\"";
   json += ",\"actualOutcome\":\"" + ImpactTypeName(value.impact_type) + "\"";
   json += ",\"period\":\"" + JsonEscape(PeriodLabel(value.period)) + "\"";
   json += ",\"unit\":\"" + UnitName(event.unit) + "\"";
   json += ",\"multiplier\":" + IntegerToString(MultiplierValue(event.multiplier));
   json += ",\"digits\":" + IntegerToString(event.digits);
   json += ",\"forecast\":" + ValueJson(value.HasForecastValue(), value.GetForecastValue());
   json += ",\"previous\":" + ValueJson(value.HasPreviousValue(), value.GetPreviousValue());
   json += ",\"actual\":" + ValueJson(value.HasActualValue(), value.GetActualValue());
   json += ",\"revisedPrevious\":" + ValueJson(value.HasRevisedValue(), value.GetRevisedValue());
    json += ",\"lastChangeId\":" + IntegerToString(changeId);
    json += "}";

    if(InpLogSamplePayload && !g_samplePayloadLogged)
    {
       Print("Calendar bridge sample payload (", InpApiKeyHeader, ": [REDACTED]): ", json);
       g_samplePayloadLogged = true;
    }

    return json;
}

//+------------------------------------------------------------------+
//| HTTP POST with bounded exponential backoff.                      |
//+------------------------------------------------------------------+
bool PostJson(string json)
{
   char data[];
   StringToCharArray(json, data, 0, WHOLE_ARRAY, CP_UTF8);
   if(ArraySize(data) > 0 && data[ArraySize(data) - 1] == 0)
   {
      ArrayResize(data, ArraySize(data) - 1);
   }

   string headers = "Content-Type: application/json\r\n"
                  + InpApiKeyHeader + ": " + InpApiKey + "\r\n";

   int attempts = (int)MathMax(0, InpMaxRetries);
   for(int attempt = 0; attempt <= attempts; attempt++)
   {
      char result[];
      string resultHeaders;
      ResetLastError();
      int status = WebRequest("POST", InpBackendUrl, headers, (int)MathMax(1000, InpTimeoutMs),
                              data, result, resultHeaders);

      if(status == 200 || status == 201)
      {
         return true;
      }

      Print("Calendar bridge: ingest failed (HTTP ", status, ", error ", GetLastError(),
            ", attempt ", attempt + 1, "/", attempts + 1, ").");

      // Configuration/auth/validation errors will not succeed on retry.
      if(status >= 400 && status < 500 && status != 429)
      {
         return false;
      }

      if(attempt < attempts)
      {
         Sleep(BackoffMilliseconds(attempt));
      }
   }

   return false;
}

int BackoffMilliseconds(int attempt)
{
   int delay = 1000;
   for(int i = 0; i < attempt && delay < 30000; i++)
   {
      delay *= 2;
   }
   return (int)MathMin(delay, 30000);
}

//+------------------------------------------------------------------+
//| Time helpers.                                                    |
//+------------------------------------------------------------------+
int ServerGmtOffsetSeconds()
{
   // Derived on every batch, so the bridge never hard-codes an offset.
   return (int)((long)TimeTradeServer() - (long)TimeGMT());
}

int RoundToQuarterHour(int seconds)
{
   // Absorb small PC clock drift; broker offsets are quarter-hour aligned in practice.
   int sign = (seconds < 0) ? -1 : 1;
   int absSeconds = MathAbs(seconds);
   int rounded = (int)(((absSeconds + 450) / 900) * 900);
   return sign * rounded;
}

string IsoServerLocal(datetime serverTime)
{
   MqlDateTime parts;
   TimeToStruct(serverTime, parts);
   return StringFormat("%04d-%02d-%02dT%02d:%02d:%02d",
                       parts.year, parts.mon, parts.day,
                       parts.hour, parts.min, parts.sec);
}

string IsoUtc(datetime serverTime, int offsetSeconds)
{
   datetime utc = (datetime)((long)serverTime - offsetSeconds);
   MqlDateTime parts;
   TimeToStruct(utc, parts);
   return StringFormat("%04d-%02d-%02dT%02d:%02d:%02dZ",
                       parts.year, parts.mon, parts.day,
                       parts.hour, parts.min, parts.sec);
}

string ValueJson(bool hasValue, double value)
{
   if(!hasValue)
   {
      return "null";
   }
   return DoubleToString(value, 8);
}

string ImportanceName(ENUM_CALENDAR_EVENT_IMPORTANCE importance)
{
   switch(importance)
   {
      case CALENDAR_IMPORTANCE_NONE:     return "none";
      case CALENDAR_IMPORTANCE_LOW:      return "low";
      case CALENDAR_IMPORTANCE_MODERATE: return "moderate";
      case CALENDAR_IMPORTANCE_HIGH:     return "high";
   }
   return "none";
}

string ImpactTypeName(ENUM_CALENDAR_EVENT_IMPACT impactType)
{
   switch(impactType)
   {
      case CALENDAR_IMPACT_POSITIVE: return "positive";
      case CALENDAR_IMPACT_NEGATIVE: return "negative";
      default: return "none";
   }
}

long MultiplierValue(ENUM_CALENDAR_EVENT_MULTIPLIER multiplier)
{
   switch(multiplier)
   {
      case CALENDAR_MULTIPLIER_NONE:      return 1;
      case CALENDAR_MULTIPLIER_THOUSANDS: return 1000;
      case CALENDAR_MULTIPLIER_MILLIONS:  return 1000000;
      case CALENDAR_MULTIPLIER_BILLIONS:  return 1000000000;
      case CALENDAR_MULTIPLIER_TRILLIONS: return 1000000000000;
   }
   return 1;
}

string UnitName(ENUM_CALENDAR_EVENT_UNIT unit)
{
   switch(unit)
   {
      case CALENDAR_UNIT_PERCENT:   return "percent";
      case CALENDAR_UNIT_CURRENCY:  return "currency";
      case CALENDAR_UNIT_VOTE:      return "vote";
      case CALENDAR_UNIT_BUILDING:  return "building";
      case CALENDAR_UNIT_HOUR:      return "hour";
      case CALENDAR_UNIT_JOB:       return "job";
      case CALENDAR_UNIT_PEOPLE:    return "people";
      case CALENDAR_UNIT_MORTGAGE:  return "mortgage";
      case CALENDAR_UNIT_RIG:       return "rig";
      case CALENDAR_UNIT_USD:       return "usd";
      case CALENDAR_UNIT_POSITION:  return "position";
      case CALENDAR_UNIT_BARREL:    return "barrel";
      case CALENDAR_UNIT_CUBICFEET: return "cubicfeet";
   }
   return "none";
}

string PeriodLabel(datetime period)
{
   MqlDateTime parts;
   if(!TimeToStruct(period, parts))
   {
      return "";
   }

   // MetaQuotes uses an unset/zero-like period for values with no reporting period.
   if(parts.year <= 1971)
   {
      return "";
   }

   static const string months[13] = { "", "Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec" };
   int month = MathMax(1, MathMin(12, parts.mon));
   string monthName = months[month];

   if(parts.day <= 1)
   {
      return monthName + " " + IntegerToString(parts.year);
   }

   return StringFormat("%04d-%02d-%02d", parts.year, parts.mon, parts.day);
}

//+------------------------------------------------------------------+
//| Minimal JSON string escaping.                                    |
//+------------------------------------------------------------------+
string JsonEscape(string value)
{
   string escaped = "";
   int length = StringLen(value);
   for(int i = 0; i < length; i++)
   {
      ushort code = StringGetCharacter(value, i);
      if(code == '"')
      {
         escaped += "\\\"";
      }
      else if(code == '\\')
      {
         escaped += "\\\\";
      }
      else if(code == '\n')
      {
         escaped += "\\n";
      }
      else if(code == '\r')
      {
         escaped += "\\r";
      }
      else if(code == '\t')
      {
         escaped += "\\t";
      }
      else if(code < 32)
      {
         escaped += StringFormat("\\u%04x", code);
      }
      else
      {
         escaped += StringSubstr(value, i, 1);
      }
   }
   return escaped;
}
