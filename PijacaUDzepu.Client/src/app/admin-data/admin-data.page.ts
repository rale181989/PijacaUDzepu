import { Component, inject } from '@angular/core';
import { AlertController, ToastController } from '@ionic/angular/lazy';
import { MaintenanceService, StorageOverview } from '../services/maintenance.service';
import { ordersWord, srPlural } from '../shared/plural';

// Podaci (SuperAdmin): koliko je baza velika i koliko raste, šta se automatski čisti i arhivira, i ručno čišćenje.
// Rokovi se menjaju env promenljivama Retention__* na Render-u (PODESAVANJA.md), ne ovde.
@Component({
  selector: 'app-admin-data',
  templateUrl: './admin-data.page.html',
  styleUrls: ['./admin-data.page.scss'],
  standalone: false,
})
export class AdminDataPage {
  private maintenance = inject(MaintenanceService);
  private toastController = inject(ToastController);
  private alertController = inject(AlertController);

  data?: StorageOverview;
  loading = false;
  error = '';
  running = false;
  readonly ordersWord = ordersWord;
  rowsWord = (n: number) => srPlural(n, 'red', 'reda', 'redova');
  private readonly monthNames = ['jan', 'feb', 'mar', 'apr', 'maj', 'jun', 'jul', 'avg', 'sep', 'okt', 'nov', 'dec'];

  ionViewWillEnter() {
    this.load();
  }

  load(event?: { target: { complete: () => void } }) {
    this.loading = !this.data;
    this.error = '';
    this.maintenance.overview().subscribe({
      next: d => { this.data = d; this.loading = false; event?.target.complete(); },
      error: err => { this.error = err.error?.message || 'Podaci nisu učitani.'; this.loading = false; event?.target.complete(); }
    });
  }

  // Anonimizacija i (uz R2) arhiva se ne mogu vratiti: prvo potvrda (DQ13)
  async runNow() {
    if (this.running) return;
    const alert = await this.alertController.create({
      header: 'Pokrenuti čišćenje?',
      message: 'Brisanje starih podataka i anonimizacija su nepovratni' + (this.data?.archiveEnabled ? ', a stare porudžbine se sele u arhivu.' : '.'),
      buttons: [
        { text: 'Nazad', role: 'cancel' },
        { text: 'Pokreni', role: 'destructive', handler: () => { this.runConfirmed(); } }
      ]
    });
    await alert.present();
  }

  private runConfirmed() {
    if (this.running) return;
    this.running = true;
    this.maintenance.run().subscribe({
      next: async run => {
        this.running = false;
        await this.toast(run.error ? `Greška: ${run.error}` : run.summary, run.error ? 'danger' : 'success');
        this.load();
      },
      error: async err => {
        this.running = false;
        await this.toast(err.error?.message || 'Čišćenje nije uspelo.', 'danger');
      }
    });
  }

  size(bytes: number): string {
    if (bytes < 1024) return `${bytes} B`;
    const units = ['KB', 'MB', 'GB', 'TB'];
    let v = bytes / 1024, i = 0;
    while (v >= 1024 && i < units.length - 1) { v /= 1024; i++; }
    return `${v.toLocaleString('sr-Latn', { maximumFractionDigits: v < 10 ? 1 : 0 })} ${units[i]}`;
  }

  monthLabel(m: { year: number; month: number }): string {
    return `${this.monthNames[m.month - 1]} ${String(m.year).slice(2)}`;
  }

  archiveMonth(month: string): string {
    const [y, m] = month.split('-').map(Number);
    return `${this.monthNames[m - 1]} ${y}`;
  }

  // Visina stubića u grafikonu porudžbina po mesecu (0–100 %)
  barHeight(count: number): number {
    const max = Math.max(1, ...(this.data?.ordersByMonth.map(m => m.count) ?? [1]));
    return Math.round((count / max) * 100);
  }

  // Prosečno porudžbina mesečno (poslednja 3 puna meseca) i procena rasta baze godišnje (~2 KB po porudžbini sa stavkama)
  get monthlyAverage(): number {
    const months = this.data?.ordersByMonth.slice(-4, -1) ?? [];
    return months.length ? Math.round(months.reduce((s, m) => s + m.count, 0) / months.length) : 0;
  }

  get yearlyGrowthBytes(): number {
    return this.monthlyAverage * 12 * 2048;
  }

  private async toast(message: string, color: string) {
    const t = await this.toastController.create({ message, duration: 4000, color, position: 'top' });
    await t.present();
  }
}
