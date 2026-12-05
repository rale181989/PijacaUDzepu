import { Injectable, NgZone, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { BehaviorSubject, Subject } from 'rxjs';
import { ToastController } from '@ionic/angular/lazy';
import * as signalR from '@microsoft/signalr';
import { Capacitor } from '@capacitor/core';
import { AuthService } from './auth.service';
import { SoundService } from './sound.service';
import { TranslateService } from './translate.service';
import { Order } from '../models/order.model';
import { environment } from '../../environments/environment';

// Tekst obaveštenja o odbijenoj porudžbini (kupac u aplikaciji i gost na stranici za praćenje)
export interface VendorLate { orderId: number; vendorName: string; vendorPhone?: string | null; minutesLeft: number; rest: boolean; pickup: boolean }

export function vendorLateText(ts: TranslateService, data: VendorLate): string {
  const key = data.rest ? 'order.vendorLateRest' : data.pickup ? 'order.vendorLatePickup' : 'order.vendorLate';
  const call = data.vendorPhone ? ' ' + ts.t('order.vendorLateCall').replace('{0}', data.vendorPhone) : '';
  return `#${data.orderId} ` + ts.t(key).replace('{0}', data.vendorName).replace('{1}', String(data.minutesLeft)) + call;
}

// Dugmad za opomenu: "Pozovi" otvara poziv prodavcu (ako ima broj), "OK" zatvara
export function vendorLateButtons(ts: TranslateService, data: VendorLate) {
  const phone = data.vendorPhone;
  return [
    ...(phone ? [{ text: ts.t('order.callVendorShort'), handler: () => { window.open('tel:' + phone.replace(/\s/g, ''), '_system'); } }] : []),
    { text: 'OK', role: 'cancel' }
  ];
}

export function rejectionText(ts: TranslateService, data: { orderId: number; vendorName?: string; message?: string }): string {
  const head = `${ts.t('orders.order')} #${data.orderId} ${ts.t('order.rejectedToast')}`;
  return data.message ? `${head}. ${data.vendorName}: ${ts.reason(data.message)}` : `${head}.`;
}

// Poruka prodavca uz promenu statusa kaže i šta se desilo: "Potvrđena · Marko Voće: Spremam…" (DK12)
export function statusMessageText(ts: TranslateService, data: { orderId: number; status?: string; vendorName?: string; message?: string }): string {
  const status = data.status ? ts.t('status.' + data.status) : '';
  return `#${data.orderId} ${status} · ${data.vendorName}: ${ts.reason(data.message)}`;
}

export type CourierEvent =
  | { type: 'new'; order: Order }
  | { type: 'unavailable'; orderId: number }
  | { type: 'status'; orderId: number; status: string };

@Injectable({ providedIn: 'root' })
export class NotificationService {
  private authService = inject(AuthService);
  private http = inject(HttpClient);
  private ngZone = inject(NgZone);
  private toastController = inject(ToastController);
  private sound = inject(SoundService);
  private ts = inject(TranslateService);

  private hubConnection: signalR.HubConnection | null = null;
  private hubUrl = environment.apiUrl.replace('/api', '/hubs/orders');
  private apiUrl = environment.apiUrl + '/orders';
  private connecting = false;

  private pendingCountSubject = new BehaviorSubject<number>(0);
  pendingCount$ = this.pendingCountSubject.asObservable();

  // Broj porudžbina koje čekaju kurira (badge u meniju kurira)
  private courierAvailableSubject = new BehaviorSubject<number>(0);
  courierAvailable$ = this.courierAvailableSubject.asObservable();

  private courierEventsSubject = new Subject<CourierEvent>();
  courierEvents$ = this.courierEventsSubject.asObservable();

  // Otvorena pitanja za podršku (badge u meniju SuperAdmin-a)
  private supportOpenSubject = new BehaviorSubject<number>(0);
  private supportRequestSubject = new Subject<number>();
  supportRequest$ = this.supportRequestSubject.asObservable();

  get supportOpenCount(): number {
    return this.supportOpenSubject.value;
  }

  // Bilo kakva promena na porudžbini (status, dodeljen kurir) - stranice se osvežavaju
  // Kupac: broj porudžbina u toku i "poskok" bedža kada stigne promena
  private customerActiveSubject = new BehaviorSubject<number>(0);
  customerActive$ = this.customerActiveSubject.asObservable();
  private customerBumpSubject = new Subject<void>();
  customerBump$ = this.customerBumpSubject.asObservable();

  private orderUpdatedSubject = new Subject<number>();
  orderUpdated$ = this.orderUpdatedSubject.asObservable();

  // Veza je ponovo uspostavljena posle prekida (zaključan telefon, mreža) - događaji iz
  // tog perioda su propušteni, pa stranice sa porudžbinama treba da se ponovo učitaju
  private resyncSubject = new Subject<void>();
  resync$ = this.resyncSubject.asObservable();

  private retryTimer: ReturnType<typeof setTimeout> | null = null;

  // Zvono: ponavlja se dok prodavac ima porudžbina na čekanju, odnosno dok kurir na smeni ima
  // neprihvaćenih (a neodbijenih) porudžbina. Dok aplikacija nije na ekranu, zvoni Android obaveštenje.
  private static readonly AlarmIntervalMs = 4000;
  private alarmTimer: ReturnType<typeof setInterval> | null = null;
  private courierOnShift = false;

  get courierAvailableCount(): number {
    return this.courierAvailableSubject.value;
  }

  get pendingCount(): number {
    return this.pendingCountSubject.value;
  }

  // vendorId tezge čija se tačka na mapi promenila (StallLocationChanged)
  private stallMovedSubject = new Subject<number>();
  stallMoved$ = this.stallMovedSubject.asObservable();

  constructor() {
    this.authService.currentUser$.subscribe(user => {
      if (user) {
        this.startConnection();
        this.loadCounts();
      } else {
        this.stopConnection();
        this.customerActiveSubject.next(0);
      }
    });

    this.pendingCount$.subscribe(() => this.updateAlarm());
    this.courierAvailable$.subscribe(() => this.updateAlarm());

    // Povratak u aplikaciju (ili na tab): Android često prekine vezu dok je ekran zaključan
    document.addEventListener('visibilitychange', () => {
      this.updateAlarm();
      if (document.visibilityState !== 'visible' || !this.authService.token) return;
      if (this.hubConnection?.state === signalR.HubConnectionState.Disconnected || !this.hubConnection) {
        this.startConnection();
      }
      this.ngZone.run(() => this.resync());
    });
  }

  private loadCounts() {
    if (this.authService.hasRole('VendorAdmin')) {
      this.loadPendingCount();
    }
    if (this.authService.hasRole('Courier')) {
      this.loadCourierAvailableCount();
      this.loadCourierShift();
    }
    if (this.authService.hasRole('SuperAdmin')) {
      this.loadSupportOpenCount();
    }
    if (this.authService.hasRole('Customer')) {
      this.loadCustomerActiveCount();
    }
  }

  get customerActiveCount(): number {
    return this.customerActiveSubject.value;
  }

  // Poziva se i posle nove porudžbine iz korpe
  loadCustomerActiveCount() {
    if (!this.authService.hasRole('Customer')) return;
    this.http.get<{ count: number }>(`${this.apiUrl}/my-active-count`).subscribe({
      next: res => this.customerActiveSubject.next(res.count),
      error: () => {}
    });
  }

  private customerChanged() {
    if (!this.authService.hasRole('Customer')) return;
    this.loadCustomerActiveCount();
    this.customerBumpSubject.next();
  }

  private loadCourierShift() {
    this.http.get<{ isOnShift: boolean }>(`${environment.apiUrl}/couriers/me`).subscribe({
      next: p => this.setCourierOnShift(p.isOnShift),
      error: () => {}
    });
  }

  // Poziva i stranica kurira kada kurir uključi/isključi smenu
  setCourierOnShift(onShift: boolean) {
    this.courierOnShift = onShift;
    this.updateAlarm();
  }

  private updateAlarm() {
    const vendorRinging = this.authService.hasRole('VendorAdmin') && this.pendingCount > 0;
    const courierRinging = this.authService.hasRole('Courier') && this.courierOnShift && this.courierAvailableCount > 0;
    // Kad aplikacija nije na ekranu, zvoni Android obaveštenje (push); bez push-a zvoni i dalje aplikacija,
    // koliko god joj Android dozvoli da radi u pozadini
    const nativeAlarms = Capacitor.isNativePlatform() && environment.pushEnabled;
    const ring = (vendorRinging || courierRinging) && (document.visibilityState === 'visible' || !nativeAlarms);

    if (ring && !this.alarmTimer) {
      this.sound.play('alarm');
      this.alarmTimer = setInterval(() => this.sound.play('alarm'), NotificationService.AlarmIntervalMs);
    } else if (!ring && this.alarmTimer) {
      clearInterval(this.alarmTimer);
      this.alarmTimer = null;
    }
  }

  // Nova porudžbina dok zvono već radi: zazvoni odmah, a ne tek na sledećem ponavljanju
  private ringAgain() {
    if (!this.alarmTimer) return;
    clearInterval(this.alarmTimer);
    this.alarmTimer = null;
  }

  // Poziva se i kad push alarm stigne dok je aplikacija otvorena (SignalR je možda propustio događaj)
  resync() {
    this.loadCounts();
    this.resyncSubject.next();
  }

  loadPendingCount() {
    this.http.get<{ count: number }>(`${this.apiUrl}/vendor-pending-count`).subscribe({
      next: res => this.pendingCountSubject.next(res.count),
      error: () => {}
    });
  }

  loadSupportOpenCount() {
    this.http.get<{ count: number }>(`${environment.apiUrl}/support/open-count`).subscribe({
      next: res => this.supportOpenSubject.next(res.count),
      error: () => {}
    });
  }

  loadCourierAvailableCount() {
    this.http.get<Order[]>(`${environment.apiUrl}/couriers/available-orders`).subscribe({
      next: orders => this.courierAvailableSubject.next(orders.length),
      error: () => {}
    });
  }

  private async startConnection() {
    if (this.connecting || this.hubConnection?.state === signalR.HubConnectionState.Connected) return;

    const token = this.authService.token;
    if (!token) return;

    this.connecting = true;
    this.clearRetry();

    if (this.hubConnection) {
      const old = this.hubConnection;
      this.hubConnection = null;
      await old.stop().catch(() => {});
    }

    // Podrazumevani withAutomaticReconnect() odustaje posle 4 pokušaja (~42 s), pa bi prodavac
    // i kurir posle dužeg prekida ostali bez obaveštenja; ovde se pokušava dok god je korisnik prijavljen
    const connection = new signalR.HubConnectionBuilder()
      .withUrl(this.hubUrl, { accessTokenFactory: () => token })
      .withAutomaticReconnect({
        nextRetryDelayInMilliseconds: ctx => [0, 2000, 5000, 10000][ctx.previousRetryCount] ?? 30000
      })
      .build();
    this.hubConnection = connection;

    connection.onreconnected(() => this.ngZone.run(() => this.resync()));

    // Zatvorena veza (npr. server je bio nedostupan duže vreme) - nova veza za 5 s
    connection.onclose(() => {
      if (this.hubConnection === connection) this.scheduleRetry();
    });

    this.hubConnection.on('NewOrder', (data: any) => {
      this.ngZone.run(async () => {
        // Brojač pokreće zvono (updateAlarm), koje traje dok porudžbina ne bude prihvaćena ili odbijena
        this.ringAgain();
        this.pendingCountSubject.next(this.pendingCount + 1);
        this.orderUpdatedSubject.next(data.orderId);
        const kind = data.fulfillment === 'Pickup' ? 'Nova rezervacija' : 'Nova porudžbina (kurir)';
        await this.showToast(`${kind} #${data.orderId} – ${data.customerName}`, 'tertiary');
      });
    });

    this.hubConnection.on('OrderStatusChanged', (data: any) => {
      this.ngZone.run(async () => {
        this.sound.play('update');
        // Kupac odmah vidi odgovor prodavca; odbijanje je crveno i ostaje dok ga ne zatvori
        if (this.authService.hasRole('Customer')) {
          if (data.status === 'Rejected') {
            await this.showToast(rejectionText(this.ts, data), 'danger', 10000);
          } else if (data.message) {
            await this.showToast(statusMessageText(this.ts, data), 'primary');
          } else if (data.status === 'InDelivery') {
            await this.showToast(`#${data.orderId}: ${this.ts.t('order.onTheWay')}`, 'success');
          } else if (data.status === 'NotDelivered') {
            await this.showToast(`#${data.orderId}: ${this.ts.t('order.notDeliveredTitle')}`, 'danger', 10000);
          } else if (data.status === 'Completed') {
            await this.showToast(`#${data.orderId}: ${this.ts.t('order.completedToast')}`, 'success');
          }
        }
        this.courierEventsSubject.next({ type: 'status', orderId: data.orderId, status: data.status });
        this.orderUpdatedSubject.next(data.orderId);
        this.customerChanged();
        if (this.authService.hasRole('VendorAdmin')) this.loadPendingCount();
      });
    });

    // Prodavac kasni sa potvrdom (watchdog posle Alerts:PendingMinutes): kupac zna koliko se još čeka i šta sledi
    this.hubConnection.on('VendorLate', (data: VendorLate) => {
      this.ngZone.run(async () => {
        if (!this.authService.hasRole('Customer')) return;
        this.sound.play('update');
        const toast = await this.toastController.create({
          message: vendorLateText(this.ts, data), duration: 15000, position: 'top', color: 'warning',
          buttons: vendorLateButtons(this.ts, data)
        });
        await toast.present();
      });
    });

    // Prodavac je pomerio ili uklonio tačku tezge: kurir i kupac sa otvorenom porudžbinom ponovo učitavaju
    this.hubConnection.on('StallLocationChanged', (data: { vendorId: number }) => {
      this.ngZone.run(() => this.stallMovedSubject.next(data.vendorId));
    });

    this.hubConnection.on('CourierAssigned', (data: any) => {
      this.ngZone.run(async () => {
        this.sound.play('update');
        this.orderUpdatedSubject.next(data.orderId);
        this.customerChanged();
        // Kupac: kurir je dodeljen (robu tek preuzima); prodavac: ko dolazi po robu
        await this.showToast(this.authService.hasRole('Customer')
          ? `#${data.orderId}: ${this.ts.t('order.courierAssignedToast')} – ${data.courierName}`
          : `Kurir ${data.courierName} dolazi po robu za porudžbinu #${data.orderId}`, 'success');
      });
    });

    this.hubConnection.on('CourierNewOrder', (order: Order) => {
      this.ngZone.run(async () => {
        this.ringAgain();
        this.courierAvailableSubject.next(this.courierAvailableCount + 1);
        this.courierEventsSubject.next({ type: 'new', order });
        this.courierNewToast(order);
      });
    });

    this.hubConnection.on('NewSupportRequest', (data: { id: number; name: string }) => {
      this.ngZone.run(async () => {
        this.sound.play('newOrder');
        this.supportOpenSubject.next(this.supportOpenCount + 1);
        this.supportRequestSubject.next(data.id);
        await this.showToast(`Novo pitanje za podršku #${data.id} – ${data.name}`, 'warning');
      });
    });

    // Porudžbina kod ove tezge više nije na čekanju (prihvaćena/odbijena, možda sa drugog uređaja) - zvono staje
    this.hubConnection.on('PendingChanged', (data: { orderId: number }) => {
      this.ngZone.run(() => {
        this.loadPendingCount();
        this.orderUpdatedSubject.next(data.orderId);
      });
    });

    // Porudžbina predugo čeka prodavca ili kurira (OrderWatchdog na serveru) - za SuperAdmin-a
    this.hubConnection.on('OrderWaiting', (data: { orderId: number; vendorName: string; reason: string; minutes: number }) => {
      this.ngZone.run(async () => {
        this.sound.play('update');
        await this.showToast(`Porudžbina #${data.orderId} (${data.vendorName}) ${data.reason} već ${data.minutes} min`, 'warning', 10000);
      });
    });

    // Proizvod za koji je kupac tražio obaveštenje ponovo je u ponudi
    this.hubConnection.on('StockAvailable', (data: { productId: number; productName: string; vendorName: string }) => {
      this.ngZone.run(async () => {
        this.sound.play('update');
        await this.showToast(`${this.ts.t('fav.backInStock')}: ${data.productName} – ${data.vendorName}`, 'success', 8000);
      });
    });

    // Kupac je ocenio porudžbinu (prodavac)
    this.hubConnection.on('OrderRated', (data: { orderId: number; vendorScore: number }) => {
      this.ngZone.run(async () => {
        this.orderUpdatedSubject.next(data.orderId);
        await this.showToast(`Nova ocena za porudžbinu #${data.orderId}: ${'★'.repeat(data.vendorScore)}`, 'success');
      });
    });

    this.hubConnection.on('CourierOrderUnavailable', (data: { orderId: number }) => {
      this.ngZone.run(() => {
        this.courierEventsSubject.next({ type: 'unavailable', orderId: data.orderId });
        this.loadCourierAvailableCount();
      });
    });

    try {
      await connection.start();
    } catch {
      // Server nedostupan pri pokretanju (npr. Render se tek budi) - pokušaj ponovo
      if (this.hubConnection === connection) this.scheduleRetry();
    }
    finally {
      this.connecting = false;
    }
  }

  private scheduleRetry() {
    this.clearRetry();
    this.retryTimer = setTimeout(() => {
      this.retryTimer = null;
      if (this.authService.token) this.startConnection();
    }, 5000);
  }

  private clearRetry() {
    if (this.retryTimer) clearTimeout(this.retryTimer);
    this.retryTimer = null;
  }

  private stopConnection() {
    this.clearRetry();
    const old = this.hubConnection;
    this.hubConnection = null;
    old?.stop().catch(() => {});
    this.courierOnShift = false;
    this.pendingCountSubject.next(0);
    this.courierAvailableSubject.next(0);
    this.supportOpenSubject.next(0);
  }

  private lastToast?: { el: HTMLIonToastElement; message: string; color: string; at: number };

  private async showToast(message: string, color: string, duration = 4000) {
    const last = this.lastToast;
    if (last && last.color === color && Date.now() - last.at < 1500 && last.message !== message) {
      message = `${last.message}\n${message}`;
      last.el.dismiss().catch(() => {});
    }
    const toast = await this.toastController.create({
      message, duration, position: 'top', color,
      buttons: duration > 4000 ? [{ text: 'OK', role: 'cancel' }] : undefined,
      cssClass: 'multiline-toast'
    });
    this.lastToast = { el: toast, message, color, at: Date.now() };
    await toast.present();
  }

  // Tura od više tezgi stiže kao više događaja (po jedan za svaku tezgu): jedna poruka "Nova tura (N tezge)" (DR17)
  private pendingCourierToast?: { checkoutId?: string | null; orders: Order[]; timer: ReturnType<typeof setTimeout> };

  private courierNewToast(order: Order) {
    const p = this.pendingCourierToast;
    if (p && order.checkoutId && p.checkoutId === order.checkoutId) {
      p.orders.push(order);
      return;
    }
    if (p) { clearTimeout(p.timer); this.flushCourierToast(); }
    this.pendingCourierToast = {
      checkoutId: order.checkoutId, orders: [order],
      timer: setTimeout(() => this.ngZone.run(() => this.flushCourierToast()), 700)
    };
  }

  private async flushCourierToast() {
    const p = this.pendingCourierToast;
    this.pendingCourierToast = undefined;
    if (!p) return;
    const first = p.orders[0];
    const text = p.orders.length > 1
      ? `Nova tura za dostavu (${p.orders.length} tezge): ${p.orders.map(o => o.vendorName).join(', ')} → ${first.deliveryAddress ?? ''}`
      : `Nova porudžbina za dostavu: ${first.vendorName} → ${first.deliveryAddress ?? ''}`;
    await this.showToast(text, 'tertiary');
  }
}
