import { ApiError } from '../api/client';
import type { EditCommand, EditorProjection } from '../api/documentEditor';

export interface CapturedCommand extends EditCommand {
  capturedRevision?: string;
  localEcho?: boolean;
  changedCharacters?: number;
  flushImmediately?: boolean;
}

interface PendingCommand {
  command: CapturedCommand;
  queued: boolean;
  resolve: (ok: boolean) => void;
}

const TEXT_ACTIONS = new Set([
  'SetInlineContent', 'ReplaceText', 'DeleteBackward', 'DeleteForward', 'Split',
  'ReplaceCellText', 'DeleteCellBackward', 'DeleteCellForward',
]);
const BATCH_DELAY_MS = 800;
const SAVE_CHARACTER_THRESHOLD = 30;
const MAX_BATCH_SIZE = 64;

/** Очередь передаёт исходные события. Применение команд и работа с текстом остаются на сервере. */
export class ServerEditQueue {
  private tail: Promise<boolean> = Promise.resolve(true);
  private running = false;
  private timer: ReturnType<typeof setTimeout> | null = null;
  private waiting: PendingCommand[] = [];
  private pending = 0;
  private frozen = false;
  private failed: CapturedCommand[] = [];
  private latest: EditorProjection | null = null;
  private previousCapture: CapturedCommand | null = null;
  private revision: string;
  private fragments: Record<string, string> = {};
  private assets: NonNullable<EditorProjection['assets']> = {};
  private readonly transport: (revision: string, command: EditCommand) => Promise<EditorProjection>;
  private readonly onProjection: (projection: EditorProjection) => void;
  private readonly onPending: (pending: number) => void;
  private readonly onError: (reason: unknown) => void;

  constructor(revision: string, transport: (revision: string, command: EditCommand) => Promise<EditorProjection>,
    onProjection: (projection: EditorProjection) => void,
    onPending: (pending: number) => void,
    onError: (reason: unknown) => void) {
    this.revision = revision;
    this.transport = transport;
    this.onProjection = onProjection;
    this.onPending = onPending;
    this.onError = onError;
  }

  adopt(projection: EditorProjection) {
    Object.assign(this.assets, projection.assets);
    if (projection.fragmentOrder) {
      const merged = { ...this.fragments, ...projection.fragments };
      this.fragments = Object.fromEntries(projection.fragmentOrder.map(key => [key, merged[key]]));
    }
    this.latest = { ...projection, assets: this.assets,
      fragments: projection.fragmentOrder ? this.fragments : projection.fragments };
    this.revision = projection.document.commitSha;
    this.onProjection(this.latest);
  }

  enqueue(command: CapturedCommand): Promise<boolean> {
    const queued = this.pending > 0;
    this.pending++;
    this.onPending(this.pending + this.failed.length);
    const completion = new Promise<boolean>(resolve => this.waiting.push({ command, queued, resolve }));
    const characters = this.waiting.reduce((total, item) => total + Math.max(1, item.command.changedCharacters ?? item.command.text?.length ?? 1), 0);
    const structural = command.flushImmediately || !TEXT_ACTIONS.has(command.action) || command.action === 'Split';
    if (!this.running && (structural || characters >= SAVE_CHARACTER_THRESHOLD)) {
      this.start();
    } else {
      if (this.timer !== null) { clearTimeout(this.timer); this.timer = null; }
      this.schedule();
    }
    return completion;
  }

  private schedule() {
    if (this.running || this.timer !== null || !this.waiting.length) return;
    this.timer = setTimeout(() => {
      this.timer = null;
      this.start();
    }, TEXT_ACTIONS.has(this.waiting[0].command.action) ? BATCH_DELAY_MS : 0);
  }

  private static sameSelection(first: CapturedCommand | null, second: CapturedCommand): boolean {
    return first !== null && first.capturedRevision === second.capturedRevision
      && first.blockId === second.blockId && first.endBlockId === second.endBlockId
      && first.start === second.start && first.end === second.end
      && first.row === second.row && first.column === second.column && first.tablePath === second.tablePath;
  }

  private start() {
    if (this.running || !this.waiting.length) return;
    if (this.timer !== null) { clearTimeout(this.timer); this.timer = null; }
    this.running = true;
    const batch = [this.waiting.shift()!];
    if (TEXT_ACTIONS.has(batch[0].command.action)) {
      while (batch.length < MAX_BATCH_SIZE && this.waiting.length && TEXT_ACTIONS.has(this.waiting[0].command.action)) {
        batch.push(this.waiting.shift()!);
      }
    }
    this.tail = this.send(batch).finally(() => {
      this.pending -= batch.length;
      this.running = false;
      this.onPending(this.pending + this.failed.length);
      this.schedule();
    });
  }

  private async send(batch: PendingCommand[]): Promise<boolean> {
    let ok = false;
    try {
      if (this.frozen) { this.failed.push(...batch.map(item => item.command)); return false; }
      const operations: EditCommand[] = [];
      let previous = this.previousCapture;
      for (const item of batch) {
        let command: EditCommand = item.command;
        const continues = item.queued && !item.command.localEcho && ServerEditQueue.sameSelection(previous, item.command);
        const emptyContinuation = operations.length > 0 && item.command.localEcho && !item.command.blockId;
        if (emptyContinuation) command = { ...command, continueFromPrevious: true };
        if (!operations.length && item.command.localEcho && !item.command.blockId && this.latest?.focusBlockId) {
          command = { ...command, blockId: this.latest.focusBlockId };
        }
        if (operations.length && continues) {
          command = { ...command, continueFromPrevious: true };
        } else if (!operations.length && continues && item.command.capturedRevision !== this.revision && this.latest?.focusBlockId) {
          command = { ...command, blockId: this.latest.focusBlockId, endBlockId: undefined,
            start: this.latest.focusOffset, end: this.latest.focusOffset,
            tablePath: this.latest.focusTablePath ?? undefined,
            row: this.latest.focusRow ?? undefined, column: this.latest.focusColumn ?? undefined };
        }
        const last = operations.at(-1);
        if (command.action === 'SetInlineContent' && last?.action === 'SetInlineContent'
            && command.blockId === last.blockId) {
          // Полный новый снимок заменяет предыдущий снимок того же абзаца в этом пакете.
          operations[operations.length - 1] = command;
        } else operations.push(command);
        previous = item.command;
      }
      const input: EditCommand = operations.length === 1 ? operations[0] : { action: 'Batch', commands: operations };
      this.adopt(await this.transport(this.revision, { ...input, knownAssets: Object.keys(this.assets), knownViewId: this.latest?.viewId }));
      this.previousCapture = batch[batch.length - 1].command;
      ok = true;
      return true;
    } catch (reason) {
      // Не теряем текст пакета при отказе одной из зависимых команд.
      if (batch.length > 1 || !(reason instanceof ApiError && reason.status === 400)) {
        this.frozen = true;
        this.failed.push(...batch.map(item => item.command));
      }
      this.onError(reason);
      return false;
    } finally {
      for (const item of batch) item.resolve(ok);
    }
  }

  async flush(): Promise<boolean> {
    while (this.running || this.waiting.length) {
      this.start();
      await this.tail;
    }
    return !this.frozen;
  }

  async retry(remote: EditorProjection): Promise<boolean> {
    await this.flush();
    if (remote.document.commitSha !== this.revision) {
      this.onError(new ApiError(409, 'Серверная версия изменилась. Правки из очереди сохранены до перезагрузки страницы.'));
      return false;
    }
    const commands = this.failed;
    this.failed = [];
    this.frozen = false;
    for (const command of commands) this.enqueue(command);
    return this.flush();
  }
}
