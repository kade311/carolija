import { AfterViewInit, Component, ElementRef, OnDestroy, ViewChild, input } from '@angular/core';
import { Product } from '../../../core/models/product.model';
import { ProductCardComponent } from '../product-card/product-card.component';
import { IconComponent } from '../icon/icon.component';

@Component({
  selector: 'app-carousel',
  imports: [ProductCardComponent, IconComponent],
  templateUrl: './carousel.component.html',
  styleUrl: './carousel.component.scss'
})
export class CarouselComponent implements AfterViewInit, OnDestroy {
  readonly items = input<Product[]>([]);
  readonly autoplayMs = input(4500);

  @ViewChild('track') track?: ElementRef<HTMLDivElement>;
  private rotationTimer?: ReturnType<typeof setInterval>;
  private paused = false;

  ngAfterViewInit(): void {
    const reduceMotion = window.matchMedia?.('(prefers-reduced-motion: reduce)').matches;
    if (!reduceMotion) {
      this.rotationTimer = setInterval(() => {
        if (!this.paused && document.visibilityState === 'visible') this.scroll(1);
      }, this.autoplayMs());
    }
  }

  ngOnDestroy(): void {
    clearInterval(this.rotationTimer);
  }

  pause(value: boolean): void {
    this.paused = value;
  }

  scroll(direction: number): void {
    const element = this.track?.nativeElement;
    if (!element) return;

    const card = element.querySelector<HTMLElement>('.slide');
    const step = card ? card.offsetWidth + 20 : 300;

    if (direction > 0 && element.scrollLeft + element.clientWidth >= element.scrollWidth - 8) {
      element.scrollTo({ left: 0, behavior: 'smooth' });
      return;
    }
    if (direction < 0 && element.scrollLeft <= 4) {
      element.scrollTo({ left: element.scrollWidth, behavior: 'smooth' });
      return;
    }
    element.scrollBy({ left: direction * step, behavior: 'smooth' });
  }
}
