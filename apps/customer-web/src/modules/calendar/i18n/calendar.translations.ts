import { Translations } from '../../../shared/i18n/languages';
import { ContentLanguage } from '../types/calendar.types';

export const calendarTranslations: Translations = {
  en: {
    'module.calendar.name': 'Calendar',
    'module.calendar.description':
      'High-impact economic events, forecasts and prior readings across currencies.',
  },
};

export type CalendarContentKey =
  | 'calendar.title'
  | 'calendar.subtitle'
  | 'calendar.timezone'
  | 'calendar.lang.aria'
  | 'calendar.next.title'
  | 'calendar.next.countdown'
  | 'calendar.next.localTime'
  | 'calendar.next.remaining'
  | 'calendar.next.none'
  | 'calendar.stale.notice'
  | 'calendar.filters.impact.aria'
  | 'calendar.filters.impact.all'
  | 'calendar.filters.impact.high'
  | 'calendar.filters.impact.medium'
  | 'calendar.filters.impact.low'
  | 'calendar.filters.currency.aria'
  | 'calendar.filters.currency.all'
  | 'calendar.filters.currency.global'
  | 'calendar.impact.high'
  | 'calendar.impact.medium'
  | 'calendar.impact.low'
  | 'calendar.event.forecast'
  | 'calendar.event.previous'
  | 'calendar.event.actual'
  | 'calendar.event.better'
  | 'calendar.event.worse'
  | 'calendar.empty.title'
  | 'calendar.empty.message'
  | 'calendar.empty.action'
  | 'calendar.error.title'
  | 'calendar.error.message'
  | 'calendar.error.retry'
  | 'calendar.loading.next'
  | 'calendar.loading.days'
  | 'calendar.loading.events'
  | 'calendar.ai.button'
  | 'calendar.ai.aria'
  | 'calendar.days.aria'
  | 'calendar.days.prev'
  | 'calendar.days.next'
  | 'calendar.days.count'
  | 'calendar.today'
  | 'calendar.tile.aria';

type CalendarContentDictionary = Record<CalendarContentKey, string>;

export const calendarContent: Record<ContentLanguage, CalendarContentDictionary> = {
  en: {
    'calendar.title': 'Economic Calendar',
    'calendar.subtitle': 'Market-moving events this week and next.',
    'calendar.timezone': 'Times shown in {tz}',
    'calendar.lang.aria': 'Event title language',
    'calendar.next.title': 'Next high-impact',
    'calendar.next.countdown': 'in {value}',
    'calendar.next.localTime': 'Local time {time}',
    'calendar.next.remaining': 'Remaining',
    'calendar.next.none': 'No high-impact events scheduled.',
    'calendar.stale.notice':
      'Live feed delayed. Showing the latest events received from MetaQuotes.',
    'calendar.filters.impact.aria': 'Filter by impact',
    'calendar.filters.impact.all': 'All',
    'calendar.filters.impact.high': 'High',
    'calendar.filters.impact.medium': 'Medium',
    'calendar.filters.impact.low': 'Low',
    'calendar.filters.currency.aria': 'Filter by currency',
    'calendar.filters.currency.all': 'All',
    'calendar.filters.currency.global': 'Global',
    'calendar.impact.high': 'High',
    'calendar.impact.medium': 'Medium',
    'calendar.impact.low': 'Low',
    'calendar.event.forecast': 'Forecast',
    'calendar.event.previous': 'Previous',
    'calendar.event.actual': 'Actual',
    'calendar.event.better': 'Better than forecast',
    'calendar.event.worse': 'Worse than forecast',
    'calendar.empty.title': 'No events match your filters',
    'calendar.empty.message': 'Try a different impact or currency.',
    'calendar.empty.action': 'Reset filters',
    'calendar.error.title': 'Could not load the calendar',
    'calendar.error.message': 'Something went wrong. Please try again.',
    'calendar.error.retry': 'Retry',
    'calendar.loading.next': 'Loading the next high-impact event',
    'calendar.loading.days': 'Loading the date strip',
    'calendar.loading.events': 'Loading events',
    'calendar.ai.button': 'Analyse with AI',
    'calendar.ai.aria': 'Analyse the selected day with AI',
    'calendar.days.aria': 'Pick a day',
    'calendar.days.prev': 'Earlier days',
    'calendar.days.next': 'Later days',
    'calendar.days.count': '{count} events',
    'calendar.today': 'Today',
    'calendar.tile.aria': '{weekday} {day}, {count} events',
  },
  es: {
    'calendar.title': 'Calendario económico',
    'calendar.subtitle': 'Eventos que mueven el mercado esta semana y la próxima.',
    'calendar.timezone': 'Horas mostradas en {tz}',
    'calendar.lang.aria': 'Idioma del título del evento',
    'calendar.next.title': 'Próximo alto impacto',
    'calendar.next.countdown': 'en {value}',
    'calendar.next.localTime': 'Hora local {time}',
    'calendar.next.remaining': 'Restante',
    'calendar.next.none': 'No hay eventos de alto impacto programados.',
    'calendar.stale.notice':
      'Feed en directo retrasado. Mostrando los últimos eventos recibidos de MetaQuotes.',
    'calendar.filters.impact.aria': 'Filtrar por impacto',
    'calendar.filters.impact.all': 'Todos',
    'calendar.filters.impact.high': 'Alto',
    'calendar.filters.impact.medium': 'Medio',
    'calendar.filters.impact.low': 'Bajo',
    'calendar.filters.currency.aria': 'Filtrar por moneda',
    'calendar.filters.currency.all': 'Todas',
    'calendar.filters.currency.global': 'Global',
    'calendar.impact.high': 'Alto',
    'calendar.impact.medium': 'Medio',
    'calendar.impact.low': 'Bajo',
    'calendar.event.forecast': 'Previsión',
    'calendar.event.previous': 'Anterior',
    'calendar.event.actual': 'Real',
    'calendar.event.better': 'Mejor que la previsión',
    'calendar.event.worse': 'Peor que la previsión',
    'calendar.empty.title': 'Ningún evento coincide con tus filtros',
    'calendar.empty.message': 'Prueba con otro impacto o moneda.',
    'calendar.empty.action': 'Restablecer filtros',
    'calendar.error.title': 'No se pudo cargar el calendario',
    'calendar.error.message': 'Algo salió mal. Inténtalo de nuevo.',
    'calendar.error.retry': 'Reintentar',
    'calendar.loading.next': 'Cargando el próximo evento de alto impacto',
    'calendar.loading.days': 'Cargando la tira de días',
    'calendar.loading.events': 'Cargando eventos',
    'calendar.ai.button': 'Analizar con IA',
    'calendar.ai.aria': 'Analizar el día seleccionado con IA',
    'calendar.days.aria': 'Elige un día',
    'calendar.days.prev': 'Días anteriores',
    'calendar.days.next': 'Días siguientes',
    'calendar.days.count': '{count} eventos',
    'calendar.today': 'Hoy',
    'calendar.tile.aria': '{weekday} {day}, {count} eventos',
  },
};
