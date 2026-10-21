import { useContext, type ReactNode } from 'react';
import { createPortal } from 'react-dom';
import { WorkspaceSidebarContext } from '../../app/WorkspaceSidebarContext';

export function WorkspaceOutline({ children }: { children: ReactNode }) {
  const host = useContext(WorkspaceSidebarContext);
  return host ? createPortal(children, host) : children;
}
