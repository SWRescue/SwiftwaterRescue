import { ChangeDetectionStrategy, Component, computed, inject, resource } from '@angular/core';
import { RouterLink } from '@angular/router';
import { TranslocoDirective } from '@jsverse/transloco';
import { SitzungService } from '../../core/anmeldung/sitzung.service';
import { SysteminfoService } from '../../core/plattform/systeminfo.service';
import { Karte } from '../../shared/karte/karte';
import { Meldung } from '../../shared/meldung/meldung';

/** Startseite: eigene Organisationen und Einladungen; zeigt, ob die API erreichbar ist. */
@Component({
  selector: 'sw-start',
  imports: [TranslocoDirective, RouterLink, Karte, Meldung],
  templateUrl: './start.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Start {
  private readonly systeminfo = inject(SysteminfoService);
  protected readonly sitzung = inject(SitzungService);

  protected readonly info = resource({ loader: () => this.systeminfo.abfragen() });
  protected readonly aktive = computed(
    () => this.sitzung.ich()?.organisationen.filter((o) => !o.eingeladen) ?? [],
  );
  protected readonly einladungen = computed(
    () => this.sitzung.ich()?.organisationen.filter((o) => o.eingeladen).length ?? 0,
  );
}
