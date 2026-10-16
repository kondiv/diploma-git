import { useCallback, useEffect, useRef, useState, type DependencyList } from 'react';

interface QueryState<T> {
  data: T | undefined;
  error: unknown;
  isLoading: boolean;
}

interface QueryOptions {
  /**
   * Показывать прежние данные, пока загружаются данные для новых зависимостей.
   * Подходит для поиска по тому же списку; для другого ресурса (другая группа, документ)
   * прежние данные сбрасываются, чтобы не показать чужое содержимое под новым адресом.
   */
  keepPreviousData?: boolean;
}

/**
 * Загружает данные при монтировании и при смене зависимостей; отменяет устаревший запрос.
 * `setData` позволяет обновить кэш ответом мутации без повторного запроса —
 * gateway ограничивает частоту запросов, поэтому лишние перезагрузки нежелательны.
 */
export function useApiQuery<T>(
  fetcher: (signal: AbortSignal) => Promise<T>,
  deps: DependencyList,
  options: QueryOptions = {},
) {
  const [state, setState] = useState<QueryState<T>>({ data: undefined, error: undefined, isLoading: true });
  const [reloadKey, setReloadKey] = useState(0);
  const fetcherRef = useRef(fetcher);
  fetcherRef.current = fetcher;
  const keepPreviousRef = useRef(options.keepPreviousData ?? false);
  keepPreviousRef.current = options.keepPreviousData ?? false;
  const lastReloadKey = useRef(reloadKey);

  useEffect(() => {
    const controller = new AbortController();
    // Явный reload того же ресурса сохраняет данные; смена зависимостей — только по опции.
    const isReload = lastReloadKey.current !== reloadKey;
    lastReloadKey.current = reloadKey;
    const keep = isReload || keepPreviousRef.current;
    setState((previous) => ({ data: keep ? previous.data : undefined, error: undefined, isLoading: true }));

    fetcherRef
      .current(controller.signal)
      .then((data) => {
        if (!controller.signal.aborted) setState({ data, error: undefined, isLoading: false });
      })
      .catch((error: unknown) => {
        if (!controller.signal.aborted) setState((previous) => ({ ...previous, error, isLoading: false }));
      });

    return () => controller.abort();
    // eslint-disable-next-line react-hooks/exhaustive-deps -- зависимости передаёт вызывающий код
  }, [...deps, reloadKey]);

  const reload = useCallback(() => setReloadKey((key) => key + 1), []);
  const setData = useCallback(
    (update: T | ((previous: T | undefined) => T)) =>
      setState((previous) => ({
        ...previous,
        data: typeof update === 'function' ? (update as (p: T | undefined) => T)(previous.data) : update,
      })),
    [],
  );

  return { ...state, reload, setData };
}
