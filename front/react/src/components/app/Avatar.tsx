import { useEffect, useState } from 'react';
import { onApiSessionReset } from '../../api/client';
import { usersApi } from '../../api/users';
import styles from './Avatar.module.css';

interface AvatarProps {
  name: string;
  /** `avatarUrl` из профиля. Загружается с токеном, поэтому `<img src>` напрямую не используется. */
  avatarUrl?: string | null;
  size?: number;
  className?: string;
}

const PALETTE = [
  ['#8B5CF6', '#3B82F6'],
  ['#7B4FEC', '#C084FC'],
  ['#3B82F6', '#22D3EE'],
  ['#6366F1', '#8B5CF6'],
  ['#0EA5E9', '#6366F1'],
];

function initials(name: string) {
  const parts = name.trim().split(/\s+/).filter(Boolean);
  if (parts.length === 0) return '?';
  const first = parts[0][0] ?? '';
  const second = parts.length > 1 ? (parts[1][0] ?? '') : (parts[0][1] ?? '');
  return (first + second).toUpperCase();
}

function colorFor(name: string) {
  let hash = 0;
  for (const char of name) hash = (hash * 31 + char.charCodeAt(0)) | 0;
  const [from, to] = PALETTE[Math.abs(hash) % PALETTE.length];
  return `linear-gradient(135deg, ${from}, ${to})`;
}

/**
 * Блобы аватаров кэшируются на время сессии: URL содержит версию, поэтому содержимое по нему не меняется.
 * Новая версия аватара того же пользователя вытесняет старую, а выход или смена пользователя
 * очищают кэш целиком и освобождают blob-URL.
 */
const avatarCache = new Map<string, Promise<string>>();

/** Адрес аватара без query: одинаков для всех версий аватара одного пользователя. */
function avatarKey(avatarUrl: string) {
  return avatarUrl.split('?')[0];
}

function forget(url: string) {
  const cached = avatarCache.get(url);
  avatarCache.delete(url);
  void cached?.then((src) => URL.revokeObjectURL(src)).catch(() => {});
}

onApiSessionReset(() => {
  for (const url of [...avatarCache.keys()]) forget(url);
});

function loadAvatar(avatarUrl: string) {
  let cached = avatarCache.get(avatarUrl);
  if (!cached) {
    for (const url of [...avatarCache.keys()]) {
      if (avatarKey(url) === avatarKey(avatarUrl)) forget(url);
    }
    cached = usersApi.getAvatar(avatarUrl).then((blob) => URL.createObjectURL(blob));
    cached.catch(() => avatarCache.delete(avatarUrl));
    avatarCache.set(avatarUrl, cached);
  }
  return cached;
}

export function Avatar({ name, avatarUrl, size = 36, className }: AvatarProps) {
  const [loaded, setLoaded] = useState<{ url: string; src: string } | null>(null);

  useEffect(() => {
    if (!avatarUrl) return;
    let cancelled = false;
    loadAvatar(avatarUrl)
      .then((src) => {
        if (!cancelled) setLoaded({ url: avatarUrl, src });
      })
      .catch(() => {
        // Без картинки остаются инициалы.
      });
    return () => {
      cancelled = true;
    };
  }, [avatarUrl]);

  const src = loaded && loaded.url === avatarUrl ? loaded.src : null;

  return (
    <span
      className={[styles.avatar, className].filter(Boolean).join(' ')}
      style={{
        width: size,
        height: size,
        fontSize: size * 0.38,
        background: src ? undefined : colorFor(name),
      }}
      title={name}
    >
      {src ? (
        <img src={src} alt="" className={styles.image} />
      ) : (
        <span aria-hidden="true">{initials(name)}</span>
      )}
    </span>
  );
}
