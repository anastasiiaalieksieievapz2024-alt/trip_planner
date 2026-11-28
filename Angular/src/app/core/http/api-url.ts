import { environment } from '../../../environments/environment';

const apiBaseUrl = environment.apiBaseUrl.replace(/\/+$/, '');

export function apiUrl(path: `/${string}`): string {
  return `${apiBaseUrl}${path}`;
}

export function isApiUrl(url: string): boolean {
  return url.startsWith(`${apiBaseUrl}/`);
}
