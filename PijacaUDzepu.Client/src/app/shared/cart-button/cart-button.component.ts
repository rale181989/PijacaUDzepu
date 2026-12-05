import { Component, OnDestroy, inject } from '@angular/core';
import { Subscription } from 'rxjs';
import { CartService } from '../../services/cart.service';
import { AuthService } from '../../services/auth.service';
import { MotionService } from '../../services/motion.service';
import { combineLatest } from 'rxjs';

// Korpa u gornjem desnom uglu na telefonu; na računaru je korpa u gornjem meniju.
// Prodavac i kurir ne kupuju, pa je ne vide ni na zajedničkim stranicama (podrška, pravne strane).
@Component({
  selector: 'app-cart-button',
  templateUrl: './cart-button.component.html',
  styleUrls: ['./cart-button.component.scss'],
  standalone: false,
})
export class CartButtonComponent implements OnDestroy {
  authService = inject(AuthService);

  count = 0;
  private sub: Subscription;

  constructor() {
    const cartService = inject(CartService);

    const motion = inject(MotionService);
    // Dok slika leti ka korpi, broj ostaje stari i raste kad sleti (DK21); smanjenje se vidi odmah
    this.sub = combineLatest([cartService.cart$, motion.flying$]).subscribe(([items, flying]) => {
      const next = items.length; // broj stavki (1,5 kg + 2 veze = 2), ne zbir količina
      if (!flying || next < this.count) this.count = next;
    });
  }

  ngOnDestroy() {
    this.sub.unsubscribe();
  }
}
