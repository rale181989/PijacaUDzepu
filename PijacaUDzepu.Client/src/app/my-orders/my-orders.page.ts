import { Component, OnDestroy, OnInit, inject } from '@angular/core';
import { OrderService } from '../services/order.service';
import { Order, CUSTOMER_CANCEL_ENABLED } from '../models/order.model';
import { AlertController, ToastController } from '@ionic/angular/lazy';
import { TranslateService } from '../services/translate.service';
import { NotificationService } from '../services/notification.service';
import { Subscription } from 'rxjs';
import { OrderActionsService } from '../services/order-actions.service';

@Component({
  selector: 'app-my-orders',
  templateUrl: './my-orders.page.html',
  styleUrls: ['./my-orders.page.scss'],
  standalone: false,
})
export class MyOrdersPage implements OnInit, OnDestroy {
  private orderService = inject(OrderService);
  private toastController = inject(ToastController);
  private alertController = inject(AlertController);
  private ts = inject(TranslateService);
  private notificationService = inject(NotificationService);
  orderActions = inject(OrderActionsService);

  orders: Order[] = [];
  // "U toku" (otvorene) i "Istorija" (završene, odbijene, otkazane); bez porudžbina u toku otvara se istorija
  tab: 'active' | 'history' = 'active';
  activeCount: number | null = null;
  private tabChosen = false;

  // Ostale porudžbine iste korpe (kurirska korpa sa više tezgi) i ukupno za plaćanje bez odbijenih
  checkoutSiblings(order: Order): { ids: string; total: number } | null {
    if (!order.checkoutId) return null;
    const group = this.orders.filter(o => o.checkoutId === order.checkoutId);
    if (group.length < 2) return null;
    const live = group.filter(o => !['Rejected', 'Cancelled', 'NotDelivered'].includes(o.status));
    return { ids: group.map(o => '#' + o.id).join(' + '), total: live.reduce((s, o) => s + o.amountToPay, 0) };
  }
  readonly canCancel = CUSTOMER_CANCEL_ENABLED;
  private sub?: Subscription;
  private loadSub?: Subscription;
  loading = false;
  hasMore = true;
  private pageSize = 20;

  async rate(order: Order, event: Event) {
    event.stopPropagation();
    const rating = await this.orderActions.rate(order);
    if (rating) order.rating = rating;
  }

  reorder(order: Order, event: Event) {
    // Kartica je link (routerLink): bez preventDefault bi dodir otvorio detalj umesto korpe
    event.stopPropagation();
    event.preventDefault();
    this.orderActions.reorder(order);
  }

  ngOnInit() {
    this.loadOrders();
    this.sub = this.notificationService.orderUpdated$.subscribe(orderId => {
      if (this.orders.some(o => o.id === orderId)) this.loadOrders();
    });
  }

  ngOnDestroy() {
    this.sub?.unsubscribe();
    this.loadSub?.unsubscribe();
  }

  // Svaki ulazak (npr. posle nove porudžbine) počinje od "U toku"
  ionViewWillEnter() {
    this.tab = 'active';
    this.tabChosen = false;
    this.loadOrders();
  }

  loadOrders() {
    // Novo učitavanje prekida prethodno i zamenjuje listu; inače se dva istovremena
    // učitavanja (ulazak na stranicu + obaveštenje) spoje i porudžbine se prikažu duplo
    this.loadSub?.unsubscribe();
    this.hasMore = true;
    this.loading = true;
    const tab = this.tab;
    this.loadSub = this.orderService.getMyOrders(0, this.pageSize, tab === 'history').subscribe({
      next: result => {
        if (tab === 'active') this.activeCount = result.totalCount;
        // Prvi ulazak bez porudžbina u toku: odmah istorija (kupac nije sam birao tab)
        if (tab === 'active' && result.totalCount === 0 && !this.tabChosen) {
          this.tab = 'history';
          this.loadOrders();
          return;
        }
        this.orders = result.items;
        this.hasMore = result.hasMore;
        this.loading = false;
      },
      error: () => this.loading = false
    });
    // Broj na tabu "U toku" je tačan i dok je otvorena istorija
    if (tab === 'history') {
      this.orderService.getMyOrders(0, 1, false).subscribe({ next: r => this.activeCount = r.totalCount, error: () => {} });
    }
  }

  // Brisanje iz istorije: kupac je više ne vidi, a prodavac, kurir i izveštaji je zadržavaju
  async deleteOrder(order: Order, event: Event) {
    event.stopPropagation();
    event.preventDefault();
    const alert = await this.alertController.create({
      header: this.ts.t('orders.deleteConfirm').replace('{0}', String(order.id)),
      message: this.ts.t('orders.deleteHint'),
      buttons: [
        { text: this.ts.t('cart.cancelBtn'), role: 'cancel' },
        { text: this.ts.t('orders.delete'), role: 'destructive', handler: () => {
          this.orderService.hideOrder(order.id).subscribe({
            next: () => { this.orders = this.orders.filter(o => o.id !== order.id); this.toast(this.ts.t('orders.deleted'), 'success'); },
            error: err => this.toast(err.error?.message || this.ts.t('error.generic'), 'danger')
          });
        } }
      ]
    });
    await alert.present();
  }

  async deleteAllFinished() {
    const alert = await this.alertController.create({
      header: this.ts.t('orders.deleteAllConfirm'),
      message: this.ts.t('orders.deleteHint'),
      buttons: [
        { text: this.ts.t('cart.cancelBtn'), role: 'cancel' },
        { text: this.ts.t('orders.deleteAll'), role: 'destructive', handler: () => {
          this.orderService.hideFinishedOrders().subscribe({
            next: r => {
              this.toast(this.ts.t(r.hidden > 0 ? 'orders.deleted' : 'orders.nothingToDelete'), r.hidden > 0 ? 'success' : 'medium');
              this.loadOrders();
            },
            error: err => this.toast(err.error?.message || this.ts.t('error.generic'), 'danger')
          });
        } }
      ]
    });
    await alert.present();
  }

  private async toast(message: string, color: string) {
    const t = await this.toastController.create({ message, duration: 2500, color, position: 'top' });
    await t.present();
  }

  // Otvorena porudžbina u istoriji je od ranijih dana (prodavac ili administrator je još nije zatvorio)
  isOpen(order: Order): boolean {
    return ['Pending', 'Confirmed', 'ReadyForPickup', 'InDelivery'].includes(order.status);
  }

  selectTab(tab: 'active' | 'history') {
    this.tabChosen = true;
    if (tab === this.tab) return;
    this.tab = tab;
    this.orders = [];
    this.loadOrders();
  }

  loadMore(event: any) {
    this.orderService.getMyOrders(this.orders.length, this.pageSize, this.tab === 'history').subscribe({
      next: result => {
        this.orders = [...this.orders, ...result.items];
        this.hasMore = result.hasMore;
        event.target.complete();
        if (!result.hasMore) event.target.disabled = true;
      },
      error: () => event.target.complete()
    });
  }

  async cancelOrder(order: Order) {
    this.orderService.cancelOrder(order.id).subscribe({
      next: async (updated) => {
        order.status = updated.status;
        const toast = await this.toastController.create({
          message: this.ts.t('order.cancelled'), duration: 2000, color: 'warning'
        });
        await toast.present();
      },
      error: async (err) => {
        const toast = await this.toastController.create({
          message: err.error?.message || this.ts.t('order.error'), duration: 2000, color: 'danger'
        });
        await toast.present();
      }
    });
  }

  itemsLabel(n: number): string {
    return this.ts.plural(n, 'items');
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

  // Uz količinu: "2 veze", "5 veza"
  getUnitLabel(unit: string, qty?: number): string {
    return this.ts.unit(unit, qty);
  }

  getStatusColor(status: string): string {
    const map: Record<string, string> = {
      'Pending': 'warning',
      'Confirmed': 'primary',
      'Rejected': 'danger',
      'ReadyForPickup': 'success',
      'InDelivery': 'tertiary',
      'Completed': 'medium',
      'Cancelled': 'medium',
      'NotDelivered': 'danger'
    };
    return map[status] || 'medium';
  }

  doRefresh(event: any) {
    this.loadOrders();
    setTimeout(() => event.target.complete(), 500);
  }
}
