import { hilfeZiel } from './hilfe-ziel';

describe('hilfeZiel', () => {
  it('führt je nach Seite zum passenden Kapitel', () => {
    expect(hilfeZiel('/o/sg/einsaetze/abc')).toEqual({ kapitel: 'einsatz' });
    expect(hilfeZiel('/o/sg/einsaetze')).toEqual({ kapitel: 'alarm' });
    expect(hilfeZiel('/o/sg/rollen')).toEqual({ kapitel: 'verwaltung', anker: 'rollen' });
    expect(hilfeZiel('/o/sg/meine-einsaetze/1')).toEqual({
      kapitel: 'auswertung',
      anker: 'meine-einsaetze',
    });
    expect(hilfeZiel('/konto')).toEqual({ kapitel: 'profil' });
    expect(hilfeZiel('/anmelden')).toEqual({ kapitel: 'start' });
  });
});
