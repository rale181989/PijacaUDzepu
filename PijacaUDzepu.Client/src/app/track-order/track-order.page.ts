import { directionsTo, marketPoint, showPickupWay, stallPoint } from '../shared/maps';
import { Component, OnDestroy, OnInit, inject } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { AlertController, ToastController } from '@ionic/angular/lazy';
import { forkJoin, of } from 'rxjs';
import { catchError, map } from 'rxjs/operators';
import * as signalR from '@microsoft/signalr';
import { OrderService } from '../services/order.service';
import { GuestOrdersService } from '../services/guest-orders.service';
import { SoundService } from '../services/sound.service';
import { rejectionText, statusMessageText, vendorLateText, vendorLateButtons, VendorLate } from '../services/notification.service';
import { OrderActionsService } from '../services/order-actions.service';
import { TranslateService } from '../services/translate.service';
import { Order, CUSTOMER_CANCEL_ENABLED } from '../models/order.model';
import { environment } from '../../environments/environment';

interface TrackedGroup {
  code: string;
  orders: Order[];
}

// Praćenje porudžbina bez naloga: /prati/{kod} prikazuje jednu kupovinu,
// a /prati sve kupovine zapamćene na ovom uređaju
@Component({
  selector: 'app-track-order',
  templateUrl: './track-order.page.html',
  styleUrls: ['./track-order.page.scss'],
  standalone: false,
})
export class TrackOrderPage implements OnInit, OnDestroy {
  private route = inject(ActivatedRoute);
  private router = inject(Router);
  private orderService = inject(OrderService);
  private guestOrders = inject(GuestOrdersService);
  private sound = inject(SoundService);
  private alertController = inject(AlertController);
  private toastController = inject(ToastController);
  private ts = inject(TranslateService);
  orderActions = inject(OrderActionsService);

  code: string | null = null;
  readonly canCancel = CUSTOMER_CANCEL_ENABLED;
  // Rezervacija: tačka tezge na mapi (na dodir) i navigacija peške do nje
  readonly stallPoint = stallPoint;
  readonly marketPoint = marketPoint;
  readonly directionsTo = directionsTo;
  readonly showPickupWay = showPickupWay;
  readonly encodeURIComponent = encodeURIComponent;
  mapOpen: Record<number, boolean> = {};

  toggleMap(orderId: number) {
    this.mapOpen = { ...this.mapOpen, [orderId]: !this.mapOpen[orderId] };
  }
  groups: TrackedGroup[] = [];
  loading = false;
  notFound = false;
  // Stigao je direktno iz korpe: prikazuje se "Hvala! Porudžbina je primljena."
  justOrdered = false;
  private hub: signalR.HubConnection | null = null;

  async rate(code: string, order: Order) {
    const rating = await this.orderActions.rate(order, code);
    if (rating) order.rating = rating;
  }

  ngOnInit() {
    this.code = this.route.snapshot.paramMap.get('code');
    this.justOrdered = this.route.snapshot.queryParamMap.has('nova');
    // Otvoren link se pamti, pa se kupovina vidi i kasnije u "Moje porudžbine"
    if (this.code) this.guestOrders.add(this.code);
    this.load();
  }

  // Ukupno za plaćanje jedne kupovine (sve tezge zajedno), bez odbijenih i otkazanih
  groupTotal(group: TrackedGroup): number {
    return group.orders
      .filter(o => !['Rejected', 'Cancelled', 'NotDelivered'].includes(o.status))
      .reduce((sum, o) => sum + o.amountToPay, 0);
  }

  // Porudžbine kupovine koje se plaćaju (bez odbijenih i otkazanih)
  activeCount(group: TrackedGroup): number {
    return group.orders.filter(o => !['Rejected', 'Cancelled', 'NotDelivered'].includes(o.status)).length;
  }

  ownAddress(code: string): string | null {
    return this.guestOrders.addressFor(code);
  }

  ngOnDestroy() {
    this.hub?.stop().catch(() => {});
  }

  get codes(): string[] {
    return this.code ? [this.code] : this.guestOrders.codes;
  }

  load() {
    const codes = this.codes;
    if (codes.length === 0) {
      this.groups = [];
      return;
    }
    this.loading = true;
    forkJoin(codes.map(code => this.orderService.track(code).pipe(
      map(orders => ({ code, orders } as TrackedGroup)),
      catchError(() => {
        // Istekao ili neispravan link više ne prikazujemo
        this.guestOrders.remove(code);
        return of(null);
      })
    ))).subscribe(results => {
      this.groups = results.filter((g): g is TrackedGroup => g !== null);
      this.notFound = !!this.code && this.groups.length === 0;
      this.loading = false;
      this.connect();
    });
  }

  private async connect() {
    if (this.hub || this.groups.length === 0) return;
    this.hub = new signalR.HubConnectionBuilder()
      .withUrl(environment.apiUrl.replace('/api', '/hubs/tracking'))
      .withAutomaticReconnect()
      .build();

    const onChange = async (data: { orderId: number; status?: string; message?: string; vendorName?: string; courierName?: string }) => {
      this.sound.play('update');
      this.load();
      // Odbijanje je crveno i ostaje dok ga gost ne zatvori
      const rejected = data.status === 'Rejected';
      const text = rejected ? rejectionText(this.ts, data)
        : data.message ? statusMessageText(this.ts, data)
        : data.courierName ? `${this.ts.t('order.courier')}: ${data.courierName}`
        : this.ts.t('track.updated');
      const toast = await this.toastController.create({
        message: text, duration: rejected ? 10000 : 4000, position: 'top', color: rejected ? 'danger' : 'primary',
        buttons: rejected ? [{ text: 'OK', role: 'cancel' }] : undefined
      });
      await toast.present();
    };
    this.hub.on('OrderStatusChanged', onChange);
    this.hub.on('CourierAssigned', onChange);
    // Prodavac je pomerio tačku tezge: mapa i "Do tezge" pokazuju novo mesto (bez poruke)
    this.hub.on('StallLocationChanged', () => this.load());
    this.hub.on('VendorLate', async (data: VendorLate) => {
      this.sound.play('update');
      const toast = await this.toastController.create({
        message: vendorLateText(this.ts, data), duration: 15000, position: 'top', color: 'warning',
        buttons: vendorLateButtons(this.ts, data)
      });
      await toast.present();
    });
    // Posle ponovnog povezivanja pretplata se obnavlja
    this.hub.onreconnected(() => this.subscribeAll());

    try {
      await this.hub.start();
      await this.subscribeAll();
    } catch {}
  }

  private async subscribeAll() {
    for (const g of this.groups) {
      await this.hub?.invoke('Subscribe', g.code).catch(() => {});
    }
  }

  async share(code: string) {
    const url = this.guestOrders.trackingUrl(code);
    try {
      if (navigator.share) {
        await navigator.share({ title: this.ts.t('track.title'), url });
        return;
      }
      await navigator.clipboard.writeText(url);
      const toast = await this.toastController.create({ message: this.ts.t('track.copied'), duration: 2000, color: 'success' });
      await toast.present();
    } catch {}
  }

  // Kupovina je gotova kada nijedna njena porudžbina nije otvorena
  isFinished(group: TrackedGroup): boolean {
    return group.orders.every(o => !['Pending', 'Confirmed', 'ReadyForPickup', 'InDelivery'].includes(o.status));
  }

  get finishedGroups(): TrackedGroup[] {
    return this.groups.filter(g => this.isFinished(g));
  }

  async deleteFinished() {
    const alert = await this.alertController.create({
      header: this.ts.t('orders.deleteAllConfirm'),
      message: this.ts.t('track.forgetConfirm'),
      buttons: [
        { text: this.ts.t('cart.cancelBtn'), role: 'cancel' },
        { text: this.ts.t('orders.deleteAll'), role: 'destructive', handler: () => {
          const codes = this.finishedGroups.map(g => g.code);
          codes.forEach(c => this.guestOrders.remove(c));
          this.groups = this.groups.filter(g => !codes.includes(g.code));
        } }
      ]
    });
    await alert.present();
  }

  // Za zajedničke računare: briše kupovinu samo sa ovog uređaja, link i dalje radi
  async forget(code: string) {
    const alert = await this.alertController.create({
      header: this.ts.t('track.forget'),
      message: this.ts.t('track.forgetConfirm'),
      buttons: [
        { text: this.ts.t('cart.cancelBtn'), role: 'cancel' },
        {
          text: this.ts.t('track.forget'),
          role: 'destructive',
          handler: () => {
            this.guestOrders.remove(code);
            this.groups = this.groups.filter(g => g.code !== code);
            if (this.code === code) this.router.navigateByUrl('/home');
          }
        }
      ]
    });
    await alert.present();
  }

  trackingUrl(code: string): string {
    return this.guestOrders.trackingUrl(code);
  }

  async cancel(code: string, order: Order) {
    const alert = await this.alertController.create({
      header: this.ts.t('orders.cancel'),
      message: `${this.ts.t('track.cancelConfirm')} #${order.id}?`,
      buttons: [
        { text: this.ts.t('cart.cancelBtn'), role: 'cancel' },
        {
          text: this.ts.t('orders.cancel'),
          role: 'destructive',
          handler: () => this.orderService.cancelTracked(code, order.id).subscribe({
            next: () => this.load(),
            error: async err => {
              const toast = await this.toastController.create({ message: err.error?.message || this.ts.t('order.error'), duration: 3000, color: 'danger' });
              await toast.present();
            }
          })
        }
      ]
    });
    await alert.present();
  }

  // Kurirska porudžbina spremna kod prodavca čeka kurira (kupac ne treba da dođe po nju)
  getStatusLabel(status: string, fulfillment?: string, order?: { courierName?: string | null; autoRejected?: boolean }): string {
    // Automatski odbijena (prodavac se nije javio) se zove "Otkazana", kao u crvenom okviru (DK19)
    if (order?.autoRejected) return this.ts.t('status.Cancelled');
    // Spremna kurirska porudžbina: kurir je ili dodeljen (dolazi po robu) ili se još čeka (DK16)
    if (status === 'ReadyForPickup' && fulfillment === 'Courier')
      return this.ts.t(order?.courierName ? 'status.ReadyCourierComing' : 'status.ReadyForCourier');
    return this.ts.t('status.' + status) || status;
  }

  getStatusColor(status: string): string {
    const map: Record<string, string> = {
      'Pending': 'warning', 'Confirmed': 'primary', 'Rejected': 'danger',
      'ReadyForPickup': 'success', 'InDelivery': 'tertiary', 'Completed': 'medium', 'Cancelled': 'medium', 'NotDelivered': 'danger'
    };
    return map[status] || 'medium';
  }

  // Uz količinu: "2 veze", "5 veza"
  getUnitLabel(unit: string, qty?: number): string {
    return this.ts.unit(unit, qty);
  }
}
