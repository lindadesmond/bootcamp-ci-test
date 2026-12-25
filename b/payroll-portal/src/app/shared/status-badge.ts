import { Component, computed, input } from '@angular/core';
import { Status } from '../data/models';

// <app-status-badge [status]="e.status" />
@Component({
  selector: 'app-status-badge',
  template: `<span class="badge" [class]="colour()">{{ status() }}</span>`,
  styles: `
    .badge { border-radius: 1rem; padding: 0.1rem 0.6rem; color: white; }
    .green { background: #2e7d32; }
    .amber { background: #8a5a00; }
    .grey { background: #5f6368; }
  `,
})
export class StatusBadge {
  // Given by the parent. A signal: read it by calling it, status()
  readonly status = input.required<Status>();

  // Worked out from status, again whenever status changes
  protected readonly colour = computed(() => {
    switch (this.status()) {
      case 'Active':
        return 'green';
      case 'OnLeave':
      case 'Suspended':
        return 'amber';
      case 'Exited':
        return 'grey';
    }
  });
}
