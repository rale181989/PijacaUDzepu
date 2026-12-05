import { Injectable } from '@angular/core';
import { BehaviorSubject } from 'rxjs';
import { Capacitor } from '@capacitor/core';
import { Haptics, ImpactStyle, NotificationType } from '@capacitor/haptics';

// Sitne animacije za kupca, kao u velikim prodavnicama:
// - flyToCart: slika proizvoda u luku "uleti" u korpu, korpa se zadrma, a broj na njoj poskoči
// - bumpCart: samo drmanje korpe (npr. "Poruči ponovo", kad nema slike odakle bi poletela)
// - celebrate: posle porudžbine zeleni krug sa kvačicom koja se iscrta i malo konfeta, sam se skloni
// Sve je Web Animations API + DOM van Angulara (ne zavisi od stranice koja se upravo menja).
// Ako je u telefonu isključeno pokretanje (prefers-reduced-motion), leta i konfeta nema.
@Injectable({ providedIn: 'root' })
export class MotionService {
  // Broj na korpi raste tek kad slika sleti (DK21): "Dodaj" najavi let pre dodavanja, korpa drži stari broj do sletanja
  readonly flying$ = new BehaviorSubject<boolean>(false);
  private flightTimer?: ReturnType<typeof setTimeout>;

  prepareFlight() {
    if (this.reduced) return;
    this.flying$.next(true);
    clearTimeout(this.flightTimer);
    this.flightTimer = setTimeout(() => this.flying$.next(false), 1500); // za svaki slučaj
  }

  endFlight() {
    clearTimeout(this.flightTimer);
    if (this.flying$.value) this.flying$.next(false);
  }

  private get reduced(): boolean {
    return typeof matchMedia === 'function' && matchMedia('(prefers-reduced-motion: reduce)').matches;
  }

  /** Slika iz kartice proizvoda leti do korpe (telefon: ikonica u zaglavlju, računar: "Korpa" u gornjem meniju). */
  flyToCart(source: Element | null | undefined) {
    const target = this.cartTarget();
    if (!target || this.reduced || !source) {
      this.endFlight();
      this.bumpCart();
      return;
    }
    const from = source.getBoundingClientRect();
    const to = target.getBoundingClientRect();
    if (from.width === 0) { this.endFlight(); this.bumpCart(); return; }

    const size = 56;
    const startX = from.left + from.width / 2 - size / 2;
    const startY = from.top + from.height / 2 - size / 2;
    const dx = to.left + to.width / 2 - size / 2 - startX;
    const dy = to.top + to.height / 2 - size / 2 - startY;

    // Spoljni element ide vodoravno, unutrašnji uspravno sa drugačijim ubrzanjem: zajedno daju luk
    const outer = document.createElement('div');
    outer.className = 'fly-to-cart';
    outer.style.cssText = `position:fixed;left:${startX}px;top:${startY}px;width:${size}px;height:${size}px;z-index:100000;pointer-events:none;`;
    const inner = document.createElement('div');
    inner.style.cssText = 'width:100%;height:100%;border-radius:50%;overflow:hidden;background:#fff;'
      + 'box-shadow:0 6px 18px rgba(20,40,20,.3);border:2px solid #fff;';
    const img = source instanceof HTMLImageElement ? source : source.querySelector('img');
    if (img?.src) {
      const clone = document.createElement('img');
      clone.src = img.src;
      clone.alt = '';
      clone.style.cssText = 'width:100%;height:100%;object-fit:cover;display:block;';
      inner.appendChild(clone);
    } else {
      inner.style.background = 'var(--ion-color-primary)';
    }
    outer.appendChild(inner);
    document.body.appendChild(outer);

    const duration = 720;
    outer.animate([{ transform: 'translateX(0)' }, { transform: `translateX(${dx}px)` }],
      { duration, easing: 'cubic-bezier(.35,0,.65,1)', fill: 'forwards' });
    const fly = inner.animate([
      { transform: 'translateY(0) scale(1)', opacity: 1 },
      { transform: `translateY(${dy * 0.25 - 40}px) scale(.85)`, opacity: 1, offset: 0.35 },
      { transform: `translateY(${dy}px) scale(.25)`, opacity: 0.7 },
    ], { duration, easing: 'cubic-bezier(.45,0,.75,.6)', fill: 'forwards' });
    fly.onfinish = () => {
      outer.remove();
      this.endFlight();
      // Broj se osveži, pa tek onda korpa zadrma i broj poskoči
      setTimeout(() => this.bumpCart(this.cartTarget() ?? target), 30);
    };
    // Za svaki slučaj (kartica nestane, animacija prekinuta)
    setTimeout(() => outer.remove(), duration + 400);
  }

  /** Korpa se zadrma, a crveni broj na njoj poskoči. */
  bumpCart(target: HTMLElement | null = this.cartTarget()) {
    if (Capacitor.isNativePlatform()) Haptics.impact({ style: ImpactStyle.Light }).catch(() => {});
    if (!target || this.reduced) return;
    target.animate([
      { transform: 'rotate(0) scale(1)' },
      { transform: 'rotate(-14deg) scale(1.12)', offset: 0.2 },
      { transform: 'rotate(11deg) scale(1.12)', offset: 0.4 },
      { transform: 'rotate(-7deg) scale(1.06)', offset: 0.6 },
      { transform: 'rotate(4deg) scale(1.02)', offset: 0.8 },
      { transform: 'rotate(0) scale(1)' },
    ], { duration: 560, easing: 'ease-out' });
    const badge = target.querySelector<HTMLElement>('.cart-count, .cart-badge');
    badge?.animate([
      { transform: 'scale(1)' }, { transform: 'scale(1.5)', offset: 0.35 }, { transform: 'scale(1)' },
    ], { duration: 420, easing: 'cubic-bezier(.2,.8,.2,1)' });
  }

  /** Posle porudžbine: kvačica u zelenom krugu i konfete preko ekrana; dodir ili 2,4 s je sklanja. */
  celebrate(title: string, text = '') {
    if (Capacitor.isNativePlatform()) Haptics.notification({ type: NotificationType.Success }).catch(() => {});
    document.querySelector('.celebrate')?.remove();
    const overlay = document.createElement('div');
    overlay.className = 'celebrate';
    // Tekst ide u stalni live region (dodat pre izmene, pa ga čitač ekrana izgovori), a sama kartica je samo slika
    this.announce(text ? `${title} ${text}` : title);
    overlay.setAttribute('aria-hidden', 'true');
    const card = document.createElement('div');
    card.className = 'celebrate-card';
    card.innerHTML = `<svg class="celebrate-check" viewBox="0 0 52 52" aria-hidden="true">
        <circle cx="26" cy="26" r="24"></circle><path d="M15 27.5l7.5 7.5L37.5 19"></path></svg>`;
    const h = document.createElement('h2');
    h.textContent = title; // textContent: prevod nikad ne postaje HTML
    card.appendChild(h);
    if (text) {
      const p = document.createElement('p');
      p.textContent = text;
      card.appendChild(p);
    }
    overlay.appendChild(card);
    if (!this.reduced) {
      const colors = ['#2e7d32', '#7cb342', '#a5cb52', '#ffb300', '#ef5350', '#42a5f5'];
      for (let i = 0; i < 26; i++) {
        const c = document.createElement('i');
        c.className = 'confetti';
        c.style.left = `${4 + Math.random() * 92}%`;
        c.style.background = colors[i % colors.length];
        c.style.animationDelay = `${Math.random() * 260}ms`;
        c.style.animationDuration = `${1300 + Math.random() * 900}ms`;
        c.style.setProperty('--drift', `${Math.round(Math.random() * 120 - 60)}px`);
        c.style.setProperty('--spin', `${Math.round(Math.random() * 720 - 360)}deg`);
        if (i % 3 === 0) c.style.borderRadius = '50%';
        overlay.appendChild(c);
      }
    }
    let closed = false;
    const close = () => {
      if (closed) return;
      closed = true;
      overlay.classList.add('closing');
      setTimeout(() => overlay.remove(), 260);
    };
    const onKey = (e: KeyboardEvent) => { if (e.key === 'Escape') close(); };
    overlay.addEventListener('click', close);
    document.addEventListener('keydown', onKey);
    document.body.appendChild(overlay);
    setTimeout(close, 2400);
    setTimeout(() => document.removeEventListener('keydown', onKey), 3000);
  }

  private announce(message: string) {
    let region = document.getElementById('app-live-region');
    if (!region) {
      region = document.createElement('div');
      region.id = 'app-live-region';
      region.setAttribute('role', 'status');
      region.setAttribute('aria-live', 'polite');
      region.style.cssText = 'position:absolute;width:1px;height:1px;overflow:hidden;clip:rect(0 0 0 0);white-space:nowrap;';
      document.body.appendChild(region);
    }
    region.textContent = '';
    const r = region;
    setTimeout(() => { r.textContent = message; }, 50);
  }

  // Vidljiva korpa: Ionic drži skrivene stranice u DOM-u, pa se uzima ona koja je stvarno na ekranu
  private cartTarget(): HTMLElement | null {
    const all = Array.from(document.querySelectorAll<HTMLElement>('app-cart-button ion-button, .desktop-nav .cart-link'));
    return all.find(e => {
      const r = e.getBoundingClientRect();
      return r.width > 0 && r.height > 0 && r.bottom > 0 && r.top < innerHeight && !e.closest('.ion-page-hidden');
    }) ?? null;
  }
}
