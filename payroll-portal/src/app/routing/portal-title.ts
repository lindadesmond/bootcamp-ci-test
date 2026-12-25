import { inject, Injectable } from '@angular/core';
import { Title } from '@angular/platform-browser';
import { RouterStateSnapshot, TitleStrategy } from '@angular/router';

// The browser tab: "Employees | Sahel payroll". The router calls this after
// each navigation, with the title the route gave.
@Injectable({ providedIn: 'root' })
export class PortalTitle extends TitleStrategy {
  private readonly title = inject(Title);

  override updateTitle(snapshot: RouterStateSnapshot): void {
    const page = this.buildTitle(snapshot);
    this.title.setTitle(page ? `${page} | Sahel payroll` : 'Sahel payroll');
  }
}
