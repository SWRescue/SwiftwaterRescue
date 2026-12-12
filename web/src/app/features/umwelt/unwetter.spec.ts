import { TestBed } from '@angular/core/testing';
import { TranslocoTestingModule } from '@jsverse/transloco';
import { describe, expect, it } from 'vitest';
import { UnwetterwarnungDto } from '../../core/api/generiert/models/unwetterwarnung-dto';
import { Unwetter, unwetterFarbe, unwetterKuenftig, unwetterText } from './unwetter';

const warnung = (teil: Partial<UnwetterwarnungDto> = {}): UnwetterwarnungDto => ({
  id: 'w1',
  typ: 'gewitter',
  stufe: 3,
  beginn: '2026-12-12T10:00:00Z',
  ende: '2026-12-12T18:00:00Z',
  gebiet: 'Bern',
  gebiete: ['a1'],
  texte: [
    { sprache: 'de', ereignis: 'Gewitter', titel: 'Warnung', beschreibung: 'Text', anweisung: '' },
    { sprache: 'fr', ereignis: 'Orages', titel: 'Alerte', beschreibung: 'Texte', anweisung: '' },
  ],
  pls: true,
  kraefte: false,
  ...teil,
});

describe('Unwetter', () => {
  it('wählt Farbe, Sprache und erkennt künftige Warnungen', () => {
    expect(unwetterFarbe(2)).toBe('#f2c200');
    expect(unwetterFarbe(4)).toBe('#e3001b');
    expect(unwetterFarbe(5)).toBe('#8b0057');
    expect(unwetterText(warnung(), 'fr')?.ereignis).toBe('Orages');
    expect(unwetterText(warnung(), 'it')?.ereignis).toBe('Gewitter');
    expect(unwetterKuenftig(warnung(), Date.parse('2026-12-12T09:00:00Z'))).toBe(true);
    expect(unwetterKuenftig(warnung(), Date.parse('2026-12-12T11:00:00Z'))).toBe(false);
  });

  it('zeigt betroffene Warnungen und den Hinweis bei nicht erreichbarer Quelle', () => {
    TestBed.configureTestingModule({
      imports: [
        Unwetter,
        TranslocoTestingModule.forRoot({
          langs: { de: {} },
          translocoConfig: { availableLangs: ['de'], defaultLang: 'de' },
        }),
      ],
    });
    const fixture = TestBed.createComponent(Unwetter);
    fixture.componentRef.setInput('daten', {
      betroffen: [warnung()],
      abgerufen: '2026-12-12T09:00:00Z',
      erreichbar: false,
    });
    fixture.detectChanges();
    const el = fixture.nativeElement as HTMLElement;
    expect(el.textContent).toContain('unwetter.nicht_erreichbar');
    expect(el.textContent).toContain('Gewitter');
    expect(el.querySelector('[data-test="unwetter-betrifft"]')?.textContent).toContain(
      'unwetter.betrifft_pls',
    );
  });
});
