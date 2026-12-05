import { Component, inject } from '@angular/core';
import { AlertController, MenuController } from '@ionic/angular/lazy';
import { Capacitor } from '@capacitor/core';
import { App } from '@capacitor/app';
import { AuthService } from './services/auth.service';
import { CartService } from './services/cart.service';
import { NotificationService } from './services/notification.service';
import { PushService } from './services/push.service';
import { GuestOrdersService } from './services/guest-orders.service';
import { TranslateService, Lang } from './services/translate.service';
import { MotionService } from './services/motion.service';
import { combineLatest } from 'rxjs';
import { Router } from '@angular/router';

@Component({
  selector: 'app-root',
  templateUrl: 'app.component.html',
  styleUrls: ['app.component.scss'],
  standalone: false,
})
export class AppComponent {
  authService = inject(AuthService);
  private motion = inject(MotionService);
  private cartService = inject(CartService);
  notificationService = inject(NotificationService);
  private pushService = inject(PushService);
  guestOrders = inject(GuestOrdersService);
  ts = inject(TranslateService);
  private menuController = inject(MenuController);
  private router = inject(Router);
  private alertController = inject(AlertController);

  cartCount = 0;
  // Dugme "Zatvori aplikaciju" ima smisla samo u APK-u (pregledač se zatvara sam)
  readonly isNative = Capacitor.isNativePlatform();

  constructor() {
    // Na računaru isto: broj u gornjem meniju raste kad slika sleti u "Korpa" (DK21)
    combineLatest([this.cartService.cart$, this.motion.flying$]).subscribe(([items, flying]) => {
      if (!flying || items.length < this.cartCount) this.cartCount = items.length; // broj stavki, ne zbir količina
    });
    // Prodavac i kurir imaju strane samo na srpskom: bez mešavine jezika u meniju (izbor jezika im se ne prikazuje)
    this.authService.currentUser$.subscribe(() => {
      if (this.authService.isStaff && this.ts.lang !== 'sr') this.ts.setLang('sr');
    });
  }

  setLang(lang: Lang) {
    this.ts.setLang(lang);
  }

  closeMenu() {
    this.menuController.close();
  }

  // Zatvara Android aplikaciju; nalog ostaje prijavljen, a obaveštenja o porudžbinama stižu i dalje (FCM)
  async exitApp() {
    await this.closeMenu();
    const alert = await this.alertController.create({
      header: this.ts.t('nav.exitConfirm'),
      message: this.ts.t('nav.exitHint'),
      buttons: [
        { text: this.ts.t('nav.exitStay'), role: 'cancel' },
        { text: this.ts.t('nav.exit'), handler: () => { App.exitApp(); } }
      ]
    });
    await alert.present();
  }

  async logout() {
    await this.pushService.unregister();
    this.authService.logout();
    this.closeMenu();
    this.router.navigateByUrl('/home');
  }
}
