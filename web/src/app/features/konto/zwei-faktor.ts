import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslocoDirective } from '@jsverse/transloco';
import { SitzungService } from '../../core/anmeldung/sitzung.service';
import { Api } from '../../core/api/generiert/api';
import { wiederherstellungscodesErneuern } from '../../core/api/generiert/fn/konto/wiederherstellungscodes-erneuern';
import { zweiFaktorAusschalten } from '../../core/api/generiert/fn/konto/zwei-faktor-ausschalten';
import { zweiFaktorBestaetigen } from '../../core/api/generiert/fn/konto/zwei-faktor-bestaetigen';
import { zweiFaktorEinrichten } from '../../core/api/generiert/fn/konto/zwei-faktor-einrichten';
import { ZweiFaktorSchluesselDto } from '../../core/api/generiert/models/zwei-faktor-schluessel-dto';
import { fehlerSchluessel } from '../../core/fehler';
import { QrCode } from '../../shared/qr-code';
import { Karte } from '../../shared/karte/karte';
import { Meldung } from '../../shared/meldung/meldung';

type Schritt = 'ruhe' | 'einrichten' | 'scannen' | 'codes' | 'erneuern' | 'ausschalten';

/** Zweiter Faktor mit Authenticator-App (TOTP) und Wiederherstellungscodes (KO-12). */
@Component({
  selector: 'sw-zwei-faktor',
  imports: [TranslocoDirective, FormsModule, QrCode, Karte, Meldung],
  templateUrl: './zwei-faktor.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ZweiFaktor {
  private readonly api = inject(Api);
  protected readonly sitzung = inject(SitzungService);

  protected readonly schritt = signal<Schritt>('ruhe');
  protected readonly passwort = signal('');
  protected readonly code = signal('');
  protected readonly schluessel = signal<ZweiFaktorSchluesselDto | null>(null);
  protected readonly codes = signal<string[]>([]);
  protected readonly fehler = signal<string | null>(null);
  protected readonly laeuft = signal(false);

  protected zu(schritt: Schritt): void {
    this.schritt.set(schritt);
    this.passwort.set('');
    this.code.set('');
    this.fehler.set(null);
    if (schritt === 'ruhe') {
      this.schluessel.set(null);
      this.codes.set([]);
    }
  }

  protected einrichten(): Promise<void> {
    return this.ausfuehren(async () => {
      this.schluessel.set(
        await this.api.invoke(zweiFaktorEinrichten, { body: { passwort: this.passwort() } }),
      );
      this.passwort.set('');
      this.schritt.set('scannen');
    });
  }

  protected bestaetigen(): Promise<void> {
    return this.ausfuehren(async () => {
      const antwort = await this.api.invoke(zweiFaktorBestaetigen, {
        body: { code: this.bereinigt() },
      });
      this.zeigeCodes(antwort.codes);
    });
  }

  protected erneuern(): Promise<void> {
    return this.ausfuehren(async () => {
      const antwort = await this.api.invoke(wiederherstellungscodesErneuern, {
        body: { passwort: this.passwort(), code: this.bereinigt() },
      });
      this.zeigeCodes(antwort.codes);
    });
  }

  protected ausschalten(): Promise<void> {
    return this.ausfuehren(async () => {
      await this.api.invoke(zweiFaktorAusschalten, {
        body: { passwort: this.passwort(), code: this.bereinigt() },
      });
      this.zu('ruhe');
    });
  }

  private zeigeCodes(codes: string[]): void {
    this.codes.set(codes);
    this.schluessel.set(null);
    this.passwort.set('');
    this.code.set('');
    this.schritt.set('codes');
  }

  private bereinigt(): string {
    return this.code().replace(/\s/g, '');
  }

  private async ausfuehren(aufgabe: () => Promise<void>): Promise<void> {
    this.laeuft.set(true);
    this.fehler.set(null);
    try {
      await aufgabe();
      await this.sitzung.ichLaden();
    } catch (fehler) {
      this.fehler.set(fehlerSchluessel(fehler));
    } finally {
      this.laeuft.set(false);
    }
  }
}
