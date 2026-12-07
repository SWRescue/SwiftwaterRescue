import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import qrcode from 'qrcode-generator';

/** QR-Code als SVG (z. B. für die Einrichtung der Authenticator-App). */
@Component({
  selector: 'sw-qr-code',
  template: `
    <svg
      [attr.viewBox]="'0 0 ' + bild().groesse + ' ' + bild().groesse"
      role="img"
      [attr.aria-label]="beschreibung()"
      shape-rendering="crispEdges"
    >
      <rect width="100%" height="100%" fill="#fff" />
      <path [attr.d]="bild().pfad" fill="#000" />
    </svg>
  `,
  styles: `
    svg {
      width: 12rem;
      height: 12rem;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class QrCode {
  readonly inhalt = input.required<string>();
  readonly beschreibung = input('');

  protected readonly bild = computed(() => {
    const code = qrcode(0, 'M');
    code.addData(this.inhalt());
    code.make();
    const anzahl = code.getModuleCount();
    const rand = 4;
    let pfad = '';
    for (let zeile = 0; zeile < anzahl; zeile++) {
      for (let spalte = 0; spalte < anzahl; spalte++) {
        if (code.isDark(zeile, spalte)) {
          pfad += `M${spalte + rand} ${zeile + rand}h1v1h-1z`;
        }
      }
    }
    return { groesse: anzahl + 2 * rand, pfad };
  });
}
