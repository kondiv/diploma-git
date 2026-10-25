import { createContext } from 'react';

/** The editor places its live outline in the workspace sidebar without duplicating it. */
export const WorkspaceSidebarContext = createContext<HTMLElement | null>(null);
