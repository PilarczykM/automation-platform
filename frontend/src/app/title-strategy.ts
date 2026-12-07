import { Injectable, inject } from '@angular/core';
import { Title } from '@angular/platform-browser';
import { RouterStateSnapshot, TitleStrategy } from '@angular/router';

export const APP_NAME = 'Ewidencja czasu pracy';

export function pageTitle(title: string): string {
  return `${title} – ${APP_NAME}`;
}

@Injectable()
export class AppTitleStrategy extends TitleStrategy {
  private readonly title = inject(Title);

  override updateTitle(snapshot: RouterStateSnapshot): void {
    const t = this.buildTitle(snapshot);
    if (t !== undefined) {
      this.title.setTitle(pageTitle(t));
    }
  }
}
