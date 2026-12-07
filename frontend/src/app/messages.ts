import { Injectable, signal } from '@angular/core';

export interface Message {
  kind: 'status' | 'alert';
  text: string;
}

@Injectable({ providedIn: 'root' })
export class Messages {
  readonly current = signal<Message | null>(null);

  status(text: string): void {
    this.current.set({ kind: 'status', text });
  }

  alert(text: string): void {
    this.current.set({ kind: 'alert', text });
  }

  clear(): void {
    this.current.set(null);
  }
}
