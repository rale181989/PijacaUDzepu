import { Component, OnInit, inject } from '@angular/core';
import { ProductService } from '../services/product.service';
import { Product } from '../models/product.model';
import { AlertController, ToastController } from '@ionic/angular/lazy';
import { environment } from '../../environments/environment';
import { srPlural } from '../shared/plural';

@Component({
  selector: 'app-vendor-products',
  templateUrl: './vendor-products.page.html',
  styleUrls: ['./vendor-products.page.scss'],
  standalone: false,
})
export class VendorProductsPage implements OnInit {
  private productService = inject(ProductService);
  private alertController = inject(AlertController);
  private toastController = inject(ToastController);

  products: Product[] = [];
  loading = false;
  apiUrl = environment.apiUrl.replace('/api', '');

  ngOnInit() { this.loadProducts(); }
  ionViewWillEnter() { this.loadProducts(); }

  loadProducts() {
    this.loading = true;
    this.productService.getMyProducts().subscribe({
      next: p => { this.products = p; this.loading = false; },
      error: () => this.loading = false
    });
  }

  async toggleAvailability(product: Product) {
    this.productService.quickUpdate(product.id, { isAvailable: !product.isAvailable }).subscribe({
      next: updated => Object.assign(product, updated)
    });
  }

  // Cena i stanje bez otvaranja forme (pijačne cene se menjaju svakodnevno)
  quick: { product: Product; price: number | null; stock: number | null } | null = null;

  quickEdit(product: Product, event: Event) {
    // Red je link ka formi (ion-item sa routerLink): bez preventDefault klik bi otvorio formu
    event.stopPropagation();
    event.preventDefault();
    this.quick = { product, price: product.price, stock: product.stockQuantity ?? null };
  }

  // Poruke ispod polja u "Cena" (DP14) i celo stanje za komade, veze… (DP13; server isto proverava)
  get priceOk(): boolean {
    return Number(this.quick?.price) > 0;
  }

  get stockError(): string {
    const text = String(this.quick?.stock ?? '').trim();
    if (!this.quick || text === '') return '';
    const stock = Number(text);
    if (!(stock >= 0)) return 'Stanje ne može biti negativno.';
    const unit = this.quick.product.unit;
    if (unit !== 'Kg' && unit !== 'Litar' && !Number.isInteger(stock)) return 'Za ovu jedinicu stanje je ceo broj.';
    return '';
  }

  saveQuick() {
    if (!this.quick || this.stockError) return;
    const { product } = this.quick;
    const price = Number(this.quick.price);
    if (!(price > 0)) return;
    const stockText = String(this.quick.stock ?? '').trim();
    const stock = stockText === '' ? null : Number(stockText);
    if (stock !== null && !(stock >= 0)) return;
    this.quick = null;
    this.productService.quickUpdate(product.id, stock === null
      ? { price, clearStock: true }
      : { price, stockQuantity: stock }).subscribe({
      next: async updated => {
        Object.assign(product, updated);
        const toast = await this.toastController.create({ message: 'Sačuvano', duration: 1500, color: 'success', position: 'top' });
        await toast.present();
      },
      error: async err => {
        const toast = await this.toastController.create({ message: err.error?.message || 'Greška pri čuvanju', duration: 3000, color: 'danger' });
        await toast.present();
      }
    });
  }

  async confirmDelete(product: Product) {
    const alert = await this.alertController.create({
      header: 'Brisanje',
      message: `Da li želite da obrišete "${product.name}"?`,
      buttons: [
        { text: 'Otkaži', role: 'cancel' },
        { text: 'Obriši', handler: () => this.deleteProduct(product) }
      ]
    });
    await alert.present();
  }

  private deleteProduct(product: Product) {
    this.productService.delete(product.id).subscribe({
      next: async () => {
        this.products = this.products.filter(p => p.id !== product.id);
        const toast = await this.toastController.create({
          message: 'Proizvod obrisan', duration: 2000, color: 'success'
        });
        await toast.present();
      }
    });
  }

  // Uz količinu sa množinom: "3 veze", "5 veza" (DP12)
  getUnitLabel(unit: string, qty?: number | null): string {
    switch (unit) {
      case 'Kg': return 'kg'; case 'Gram': return 'g'; case 'Komad': return 'kom';
      case 'Veza': return qty == null ? 'veza' : srPlural(qty, 'veza', 'veze', 'veza');
      case 'Litar': return 'l'; case 'Pakovanje': return 'pak'; case 'Kutija': return 'kut';
      case 'Flasa': return qty == null ? 'flaša' : srPlural(qty, 'flaša', 'flaše', 'flaša');
      default: return unit;
    }
  }

  getImageUrl(imageUrl?: string): string {
    if (!imageUrl) return 'assets/placeholder.svg';
    if (imageUrl.startsWith('http')) return imageUrl;
    return this.apiUrl + imageUrl;
  }

  doRefresh(event: any) {
    this.loadProducts();
    setTimeout(() => event.target.complete(), 500);
  }
}
