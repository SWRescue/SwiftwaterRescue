import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { TranslocoDirective } from '@jsverse/transloco';
import { StandDto } from '../../core/api/generiert/models/stand-dto';

/** Stand einer Ausbildung als farbige Kennzeichnung (AU-03). */
@Component({
  selector: 'sw-ausbildung-stand',
  imports: [TranslocoDirective, DatePipe],
  template: `<span
    *transloco="let t"
    class="chip"
    [class.gut]="art() === 'gut'"
    [class.warnung]="art() === 'warnung'"
    [class.schlecht]="art() === 'schlecht'"
    [attr.data-stand]="stand().stand"
    >{{ t('ausbildung.stand.' + stand().stand) }}
    @if (stand().ablauf) {
      {{ stand().ablauf | date: 'dd.MM.yyyy' }}
    }
  </span>`,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class StandChip {
  readonly stand = input.required<StandDto>();
  protected readonly art = computed(() => {
    switch (this.stand().stand) {
      case 'gueltig':
        return 'gut';
      case 'laeuft_bald_ab':
        return 'warnung';
      case 'abgelaufen':
      case 'fehlt':
        return 'schlecht';
      default:
        return '';
    }
  });
}
