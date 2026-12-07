import { TestBed } from '@angular/core/testing';
import { describe, expect, it } from 'vitest';
import { QrCode } from './qr-code';

describe('QrCode', () => {
  it('zeichnet den Inhalt als SVG', async () => {
    const fixture = TestBed.createComponent(QrCode);
    fixture.componentRef.setInput('inhalt', 'otpauth://totp/Swiftwater:anna?secret=ABC');
    fixture.componentRef.setInput('beschreibung', 'QR');
    await fixture.whenStable();

    const svg = (fixture.nativeElement as HTMLElement).querySelector('svg');
    expect(svg?.getAttribute('aria-label')).toBe('QR');
    expect(svg?.querySelector('path')?.getAttribute('d')?.length).toBeGreaterThan(100);
  });
});
