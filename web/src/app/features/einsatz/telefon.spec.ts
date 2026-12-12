import { telLink } from './telefon';

describe('telLink', () => {
  it('lässt nur Ziffern und ein führendes Plus', () => {
    expect(telLink('+41 (79) 123-45 67')).toBe('tel:+41791234567');
    expect(telLink('079 1+23')).toBe('tel:079123');
  });
  it('ohne Nummer kein Link', () => {
    expect(telLink(null)).toBeNull();
    expect(telLink('javascript:12')).toBeNull();
  });
});
