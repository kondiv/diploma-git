export interface BlockEditorController {
  focusBlock: (id: string, offset?: number, align?: ScrollLogicalPosition) => void;
  setLink?: (blockId: string, text: string, link: string | null) => boolean;
  toggleBold?: () => void;
  captureSelection?: () => { blockId?: string | null; endBlockId?: string; start?: number; end?: number } | null;
}
