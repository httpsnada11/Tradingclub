import { Translations } from '../../../shared/i18n/languages';

export const dashboardTranslations: Translations = {
  en: {
    'module.dashboard.name': 'Dashboard',
    'module.dashboard.description':
      'Your trading club home base: news, calendar, events and shortcuts.',

    'dashboard.ticker.aria': 'Live headlines and economic calendar',
    'dashboard.ticker.forecast': 'Forecast',
    'dashboard.ticker.errorTitle': 'Could not load the ticker',
    'dashboard.ticker.emptyTitle': 'No headlines yet',
    'dashboard.ticker.emptyMessage': 'News and calendar events will appear here.',
    'dashboard.ticker.newsUnavailable': 'Headlines temporarily unavailable',
    'dashboard.ticker.calendarUnavailable': 'Calendar temporarily unavailable',

    'dashboard.broker.pendingTitle': 'Account verification pending',
    'dashboard.broker.pendingMessage':
      'Your {broker} account is pending verification. Open your account to finish onboarding.',
    'dashboard.broker.openAccount': 'Open my account',

    'dashboard.hero.welcome': 'Welcome back,',
    'dashboard.hero.subtitle':
      'Open an app from the Apps menu, or pick up where you left off below.',
    'dashboard.hero.errorTitle': 'Could not load your greeting',
    'dashboard.hero.emptyTitle': 'No summary yet',
    'dashboard.hero.emptyMessage': 'Complete your profile to see your welcome summary.',

    'dashboard.feed.title': "What's new",
    'dashboard.feed.tag.calendar': 'Calendar',
    'dashboard.feed.tag.notification': 'Notification',
    'dashboard.feed.loadMore': 'Load more',
    'dashboard.feed.loadingMore': 'Loading…',
    'dashboard.feed.errorTitle': 'Could not load updates',
    'dashboard.feed.emptyTitle': 'Nothing new right now',
    'dashboard.feed.emptyMessage': 'Check back later for the latest updates.',

    'dashboard.events.title': 'Upcoming events',
    'dashboard.events.subtitle': 'Live sessions, workshops and community calls.',
    'dashboard.events.seeAll': 'See all',
    'dashboard.events.online': 'Online',
    'dashboard.events.youtube': 'YouTube',
    'dashboard.events.action.register': 'Register',
    'dashboard.events.action.join': 'Join',
    'dashboard.events.errorTitle': 'Could not load events',
    'dashboard.events.emptyTitle': 'No upcoming events',
    'dashboard.events.emptyMessage': 'Upcoming sessions will appear here.',

    'dashboard.features.aria': 'Shortcuts',
    'dashboard.features.tradingAi.subtitle': 'Ask the assistant',
    'dashboard.features.tradingAi.cta': 'Open assistant',
    'dashboard.features.calendar.subtitle': "Don't get caught out",
    'dashboard.features.calendar.cta': 'See the week',
    'dashboard.features.journal.subtitle': "Log today's trades",
    'dashboard.features.journal.cta': 'Open journal',
  },
};
