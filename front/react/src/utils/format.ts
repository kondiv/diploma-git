const dateFormatter = new Intl.DateTimeFormat('ru-RU', { day: '2-digit', month: '2-digit', year: 'numeric' });
const timeFormatter = new Intl.DateTimeFormat('ru-RU', { hour: '2-digit', minute: '2-digit' });
const relativeFormatter = new Intl.RelativeTimeFormat('ru-RU', { numeric: 'auto' });

/** Бэкенд отдаёт DateTime в UTC без суффикса `Z` — дописываем его, чтобы не сместить время. */
function parse(value: string) {
  return new Date(/[zZ]|[+-]\d\d:?\d\d$/.test(value) ? value : `${value}Z`);
}

export function formatDate(value: string) {
  return dateFormatter.format(parse(value));
}

export function formatTime(value: string | Date) {
  return timeFormatter.format(typeof value === 'string' ? parse(value) : value);
}

/** «5 минут назад», «вчера», затем дата. */
export function formatRelative(value: string) {
  const diffSeconds = Math.round((parse(value).getTime() - Date.now()) / 1000);
  const abs = Math.abs(diffSeconds);
  if (abs < 45) return 'только что';
  if (abs < 3600) return relativeFormatter.format(Math.round(diffSeconds / 60), 'minute');
  if (abs < 86400) return relativeFormatter.format(Math.round(diffSeconds / 3600), 'hour');
  if (abs < 7 * 86400) return relativeFormatter.format(Math.round(diffSeconds / 86400), 'day');
  return formatDate(value);
}

const PLURAL = new Intl.PluralRules('ru-RU');

/** Склонение: plural(3, ['участник', 'участника', 'участников']). */
export function plural(count: number, [one, few, many]: [string, string, string]) {
  const form = PLURAL.select(count);
  return `${count} ${form === 'one' ? one : form === 'few' ? few : many}`;
}
