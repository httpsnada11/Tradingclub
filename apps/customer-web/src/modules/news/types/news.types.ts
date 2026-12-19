export type NewsCategory = 'forex' | 'markets' | 'crypto' | string;

export interface NewsItemDto {
  id: string;
  sourceName: string;
  sourceHandle: string;
  title: string;
  titleEn: string;
  titleEs?: string | null;
  summary?: string | null;
  url: string;
  imageUrl?: string | null;
  publishedAtUtc: string;
  category: string;
  tickers: string[];
  saved: boolean;
}

export interface NewsFeedResponse {
  items: NewsItemDto[];
  nextCursor?: string | null;
}

export interface NewsCategoryDto {
  id: string;
  labelKey: string;
}

export interface NewsNewCountResponse {
  count: number;
}
