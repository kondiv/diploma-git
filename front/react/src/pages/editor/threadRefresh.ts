/** One refresh after a pause; the thread schedules the next one after the request finishes. */
export function subscribeThreadRefresh(refresh: () => void) {
  const timer = document.hidden ? undefined : setTimeout(() => {
    if (!document.hidden) refresh();
  }, 4000);
  const onVisibility = () => {
    clearTimeout(timer);
    if (!document.hidden) refresh();
  };
  document.addEventListener('visibilitychange', onVisibility);
  return () => {
    clearTimeout(timer);
    document.removeEventListener('visibilitychange', onVisibility);
  };
}
