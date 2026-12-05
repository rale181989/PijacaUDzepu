import { csvCell } from './csv';

describe('csvCell', () => {
  it('neutrališe formule (SW6)', () => {
    expect(csvCell('=HYPERLINK("http://x")')).toBe(`"'=HYPERLINK(""http://x"")"`);
    expect(csvCell('+381641234567')).toBe("'+381641234567");
    expect(csvCell('@SUM(A1)')).toBe("'@SUM(A1)");
    expect(csvCell('-5')).toBe("'-5");
  });

  it('brojevi i običan tekst ostaju isti', () => {
    expect(csvCell(-5)).toBe('-5');
    expect(csvCell(1.5)).toBe('1,5');
    expect(csvCell('Paradajz; domaći')).toBe('"Paradajz; domaći"');
    expect(csvCell(null)).toBe('');
  });
});
