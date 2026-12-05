import { Pipe, PipeTransform, inject } from '@angular/core';
import { TranslateService } from '../services/translate.service';

// Gotov razlog odbijanja ili nedostavljanja ("Nestalo je robe") na jeziku kupca; slobodan tekst ostaje kakav je
@Pipe({ name: 'reason', pure: false, standalone: false })
export class ReasonPipe implements PipeTransform {
  private ts = inject(TranslateService);

  transform(text?: string | null): string {
    return this.ts.reason(text);
  }
}
