// Izvoz tabele u CSV koji Excel otvara ispravno: UTF-8 sa BOM (š, ć, č...) i ";" kao razdvajač
// (srpska podešavanja Excel-a koriste zarez za decimale, pa "," ne može da razdvaja kolone).
// Tekst koji počinje sa = + - @ (ili tab/CR) Excel izvršava kao formulu: ime gosta "=HYPERLINK(...)" bi pri otvaranju
// izveštaja poslalo podatke iz susednih ćelija na tuđu adresu (agenti SW6). Apostrof ispred ga ostavlja običnim tekstom.
export function csvCell(v: string | number | null | undefined): string {
  if (v === null || v === undefined) return '';
  let text = typeof v === 'number' ? String(v).replace('.', ',') : v;
  if (typeof v === 'string' && /^[=+\-@\t\r]/.test(text)) text = "'" + text;
  return /[";\n\r]/.test(text) ? `"${text.replace(/"/g, '""')}"` : text;
}

export function downloadCsv(fileName: string, headers: string[], rows: (string | number | null | undefined)[][]) {
  const csv = [headers, ...rows].map(r => r.map(csvCell).join(';')).join('\r\n');
  const blob = new Blob(['﻿' + csv], { type: 'text/csv;charset=utf-8' });
  const url = URL.createObjectURL(blob);
  const a = document.createElement('a');
  a.href = url;
  a.download = fileName.endsWith('.csv') ? fileName : fileName + '.csv';
  document.body.appendChild(a);
  a.click();
  a.remove();
  setTimeout(() => URL.revokeObjectURL(url), 1000);
}
