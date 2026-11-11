export interface BlockEditorController {
  focusBlock: (id: string, offset?: number, align?: ScrollLogicalPosition) => void;
  toggleBold?: () => void;
  captureSelection?: () => { blockId?: string | null; endBlockId?: string; start?: number; end?: number } | null;
}
