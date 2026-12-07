import { ChangeDetectionStrategy, Component, inject, resource } from '@angular/core';
import { TranslocoDirective } from '@jsverse/transloco';
import { SysteminfoService } from '../../core/plattform/systeminfo.service';
import { Sprachwahl } from '../../shared/sprachwahl/sprachwahl';

/** Startseite des Grundgerüsts (Etappe 0): zeigt, ob die API erreichbar ist. */
@Component({
  selector: 'sw-start',
  imports: [TranslocoDirective, Sprachwahl],
  templateUrl: './start.html',
  styleUrl: './start.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Start {
  private readonly systeminfo = inject(SysteminfoService);

  protected readonly info = resource({ loader: () => this.systeminfo.abfragen() });
}
