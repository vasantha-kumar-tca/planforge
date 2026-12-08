import { type EventSourceLike } from '../data-access/document-events.service';
import { type DocumentProgressEvent } from '../models/document.model';
import { type AgentText, type ExternalCall } from '../models/planning.model';

const CLOSED = 2;

/** A stand-in for the browser's `EventSource` that a spec drives by hand. */
export class FakeEventSource implements EventSourceLike {
  readyState = 1;
  closed = false;
  private readonly listeners = new Map<string, ((event: MessageEvent<string>) => void)[]>();

  constructor(readonly url: string) {}

  addEventListener(type: string, listener: (event: MessageEvent<string>) => void): void {
    this.listeners.set(type, [...(this.listeners.get(type) ?? []), listener]);
  }

  close(): void {
    this.closed = true;
    this.readyState = CLOSED;
  }

  emitProgress(event: DocumentProgressEvent): void {
    this.dispatch('progress', JSON.stringify(event));
  }

  emitRaw(data: string): void {
    this.dispatch('progress', data);
  }

  /** An `agent-text` event; a string is sent as it is, to test malformed data. */
  emitAgentText(payload: AgentText | string): void {
    this.dispatch('agent-text', typeof payload === 'string' ? payload : JSON.stringify(payload));
  }

  /** An `external-call` event; a string is sent as it is, to test malformed data. */
  emitExternalCall(payload: ExternalCall | string): void {
    this.dispatch('external-call', typeof payload === 'string' ? payload : JSON.stringify(payload));
  }

  /** The browser reports a failed connection; `final` means it will not retry. */
  emitError(final = false): void {
    if (final) {
      this.readyState = CLOSED;
    }
    this.dispatch('error', '');
  }

  private dispatch(type: string, data: string): void {
    for (const listener of this.listeners.get(type) ?? []) {
      listener(new MessageEvent(type, { data }));
    }
  }
}

/** Collects every source the code under test opens, newest last. */
export class FakeEventSources {
  readonly opened: FakeEventSource[] = [];

  readonly factory = (url: string): FakeEventSource => {
    const source = new FakeEventSource(url);
    this.opened.push(source);
    return source;
  };

  last(): FakeEventSource {
    const source = this.opened.at(-1);
    if (source === undefined) {
      throw new Error('No event source was opened.');
    }
    return source;
  }
}
