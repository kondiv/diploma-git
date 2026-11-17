import { apiRequest } from './client';
import type { DocumentComment, DocumentDetails, DocumentPageSetup, ServerBlockType, TextAlignment } from './documents';

export interface EditCommand {
  action: string;
  commands?: EditCommand[];
  continueFromPrevious?: boolean;
  knownAssets?: string[];
  knownViewId?: string | null;
  blockId?: string | null;
  sourceBlockId?: string;
  endBlockId?: string;
  start?: number;
  end?: number;
  runs?: import('../documents/localInlineEditing').InlineRun[];
  text?: string | null;
  link?: string | null;
  type?: ServerBlockType;
  alignment?: TextAlignment;
  listLevel?: number | null;
  listStartAt?: number | null;
  bookmark?: string | null;
  pageSetup?: DocumentPageSetup | null;
  caption?: string | null;
  tablePath?: string;
  imageIndex?: number;
  value?: number;
  row?: number;
  column?: number;
  widthMm?: number;
  imageDataBase64?: string;
  contentType?: string;
}

export interface EditorProjection {
  document: DocumentDetails;
  html: string;
  viewId?: string | null;
  canvasStyle?: string | null;
  fragmentOrder?: string[] | null;
  fragments?: Record<string, string> | null;
  assets?: Record<string, { contentType: string; dataBase64: string }>;
  comments?: DocumentComment[];
  focusBlockId: string | null;
  focusOffset: number;
  sources: { id: string; text: string; number: number; bookmark: string }[];
  citationTarget: { blockId: string; offset: number } | null;
  focusTablePath?: string | null;
  focusRow: number | null;
  focusColumn: number | null;
}

export const documentEditorApi = {
  get: (id: string, signal?: AbortSignal) =>
    apiRequest<EditorProjection>(`/api/v1/documents/${id}/editor`, { signal }),
  edit: (id: string, expectedCommitSha: string, command: EditCommand) =>
    apiRequest<EditorProjection>(`/api/v1/documents/${id}/editor`, {
      method: 'POST', body: { ...command, expectedCommitSha,
        commands: command.commands?.map(operation => ({ ...operation, expectedCommitSha })),
      },
    }),
};
