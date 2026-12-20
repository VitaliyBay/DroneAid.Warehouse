import { AfterViewInit, Component, ElementRef, HostListener, inject, OnDestroy, output, signal, viewChild, ChangeDetectionStrategy } from '@angular/core';
import type { IScannerControls } from '@zxing/browser';
import type { DecodeHintType } from '@zxing/library';

import { catchError, firstValueFrom, forkJoin, map, of } from 'rxjs';

import { DroneService } from '../core/drone.service';
import { extractDroneCode, ocrCodeCandidates } from '../core/scan-code';
import { rotateHalfTurn } from '../core/scan-image';
import { I18nService } from '../i18n/i18n.service';

type ScanState = 'starting' | 'scanning' | 'unavailable';

/**
 * Full-screen scanner for QR codes, barcodes and printed text codes (for example DABCN0021).
 * Text is read with in-browser OCR (tesseract.js, self-hosted under /ocr) next to the ZXing decoder.
 * Uses the rear camera (works on Android and iPhone) and falls back to reading a photo,
 * which also works where the camera is blocked or the site is not served over HTTPS.
 * The ZXing decoder (and the jsQR fallback for photos) is loaded only when the scanner opens, so it does not slow the app down.
 */
@Component({
  selector: 'app-code-scanner',
  template: `
    <div class="backdrop" role="dialog" aria-modal="true" [attr.aria-label]="i18n.t('scan.title')">
      <div class="panel">
        <div class="bar">
          <h2>{{ i18n.t('scan.title') }}</h2>
          <button #closeButton type="button" class="da-btn da-btn-secondary da-btn-small" (click)="closed.emit()">
            {{ i18n.t('scan.close') }}
          </button>
        </div>

        <div class="view" [class.is-off]="state() === 'unavailable'">
          <video #video playsinline muted autoplay></video>
          @if (state() === 'scanning') {
            <div class="frame" aria-hidden="true"></div>
          }
          @if (state() === 'starting') {
            <p class="overlay">{{ i18n.t('scan.starting') }}</p>
          }
        </div>

        @if (pending() !== null) {
          <form class="confirm" (submit)="confirm($event)">
            <label for="scanned-code">{{ i18n.t('scan.confirmLabel') }}</label>
            <input
              #codeInput
              id="scanned-code"
              class="da-input"
              type="text"
              maxlength="50"
              autocomplete="off"
              autocapitalize="characters"
              spellcheck="false"
              [value]="pending()"
              (input)="pending.set(codeInput.value)"
            />
            <div class="actions">
              <button type="submit" class="da-btn da-btn-accent">{{ i18n.t('scan.confirmUse') }}</button>
              <button type="button" class="da-btn da-btn-secondary" (click)="scanAgain()">{{ i18n.t('scan.again') }}</button>
            </div>
          </form>
        } @else {
          <p class="da-hint">{{ i18n.t('scan.hint') }}</p>
        }
        @if (message()) {
          <p class="da-error" role="alert">{{ message() }}</p>
        }

        <label class="da-btn da-btn-secondary photo" [hidden]="pending() !== null">
          {{ i18n.t('scan.photo') }}
          <input class="da-visually-hidden" type="file" accept="image/*" capture="environment" (change)="onPhoto($event)" />
        </label>
      </div>
    </div>
  `,
  changeDetection: ChangeDetectionStrategy.Eager,
  styles: `
    .backdrop {
      align-items: center;
      background: rgb(11 26 107 / 78%);
      display: flex;
      inset: 0;
      justify-content: center;
      padding: var(--da-space-3);
      position: fixed;
      z-index: 100;
    }

    .panel {
      background: var(--da-surface);
      border-radius: var(--da-radius-lg);
      box-shadow: var(--da-shadow-md);
      display: grid;
      gap: var(--da-space-3);
      max-height: 100%;
      max-width: 32rem;
      overflow: auto;
      padding: var(--da-space-4);
      width: 100%;
    }

    .bar {
      align-items: center;
      display: flex;
      gap: var(--da-space-3);
      justify-content: space-between;
    }

    h2 {
      font-size: var(--da-text-lg);
      margin: 0;
    }

    .view {
      aspect-ratio: 4 / 3;
      background: var(--da-navy);
      border-radius: var(--da-radius-md);
      overflow: hidden;
      position: relative;
    }

    .view.is-off {
      display: none;
    }

    video {
      height: 100%;
      object-fit: cover;
      width: 100%;
    }

    .frame {
      border: 3px solid var(--da-yellow);
      border-radius: var(--da-radius-md);
      inset: 18%;
      pointer-events: none;
      position: absolute;
    }

    .overlay {
      align-items: center;
      color: var(--da-text-on-blue);
      display: flex;
      inset: 0;
      justify-content: center;
      margin: 0;
      position: absolute;
    }

    .confirm {
      display: grid;
      gap: var(--da-space-2);
    }

    .confirm input {
      font-size: var(--da-text-lg);
      letter-spacing: 0.04em;
    }

    .actions {
      display: flex;
      flex-wrap: wrap;
      gap: var(--da-space-2);
    }

    .actions .da-btn {
      flex: 1 1 8rem;
      justify-content: center;
    }

    .photo {
      cursor: pointer;
      justify-content: center;
      position: relative;
    }

    .photo:focus-within {
      box-shadow: var(--da-focus-ring);
    }
  `
})
export class CodeScannerComponent implements AfterViewInit, OnDestroy {
  readonly i18n = inject(I18nService);
  private readonly drones = inject(DroneService);

  /** Raw text read from a code. */
  readonly scanned = output<string>();
  readonly closed = output<void>();

  readonly state = signal<ScanState>('starting');
  readonly message = signal('');
  /** Code read from the camera or a photo, waiting for the user to confirm or correct it. */
  readonly pending = signal<string | null>(null);

  private readonly video = viewChild.required<ElementRef<HTMLVideoElement>>('video');
  private readonly closeButton = viewChild.required<ElementRef<HTMLButtonElement>>('closeButton');
  private controls: IScannerControls | null = null;
  private destroyed = false;
  private done = false;
  private ocrWorker: import('tesseract.js').Worker | null = null;
  private ocrTimer: ReturnType<typeof setTimeout> | null = null;
  private lastOcrCode: string | null = null;
  /** The label may be held upside down: when a frame has no code, the next one is turned by 180 degrees. */
  private ocrUpsideDown = false;

  /** The element that had the focus before the dialog opened; it gets the focus back on close. */
  private readonly opener = document.activeElement as HTMLElement | null;
  private readonly host = inject(ElementRef<HTMLElement>);

  async ngAfterViewInit(): Promise<void> {
    this.closeButton().nativeElement.focus();
    await this.startCamera();
  }

  ngOnDestroy(): void {
    this.opener?.focus?.();
    this.destroyed = true;
    this.controls?.stop();
    if (this.ocrTimer) {
      clearTimeout(this.ocrTimer);
    }
    void this.ocrWorker?.terminate();
  }

  /** The dialog is modal: Tab and Shift+Tab stay inside it. */
  @HostListener('keydown', ['$event'])
  trapFocus(event: KeyboardEvent): void {
    if (event.key !== 'Tab') {
      return;
    }
    const focusable = Array.from(
      (this.host.nativeElement as HTMLElement).querySelectorAll<HTMLElement>(
        'button:not([disabled]), input:not([disabled]), [href], select, textarea, [tabindex]:not([tabindex="-1"])'
      )
    ).filter((element) => element.offsetParent !== null);
    if (focusable.length === 0) {
      return;
    }
    const first = focusable[0];
    const last = focusable[focusable.length - 1];
    const active = document.activeElement;
    if (event.shiftKey && (active === first || !this.host.nativeElement.contains(active))) {
      event.preventDefault();
      last.focus();
    } else if (!event.shiftKey && (active === last || !this.host.nativeElement.contains(active))) {
      event.preventDefault();
      first.focus();
    }
  }

  @HostListener('document:keydown.escape')
  onEscape(): void {
    this.closed.emit();
  }

  private async createReader() {
    const [{ BrowserMultiFormatReader }, { BarcodeFormat, DecodeHintType: Hint }] = await Promise.all([
      import('@zxing/browser'),
      import('@zxing/library')
    ]);
    const hints = new Map<DecodeHintType, unknown>([
      [
        Hint.POSSIBLE_FORMATS,
        [BarcodeFormat.QR_CODE, BarcodeFormat.CODE_128, BarcodeFormat.CODE_39, BarcodeFormat.DATA_MATRIX, BarcodeFormat.EAN_13]
      ],
      [Hint.TRY_HARDER, true]
    ]);
    return new BrowserMultiFormatReader(hints, { delayBetweenScanAttempts: 120 });
  }

  private async startCamera(): Promise<void> {
    if (!window.isSecureContext || !navigator.mediaDevices?.getUserMedia) {
      this.unavailable('scan.insecure');
      return;
    }
    try {
      const reader = await this.createReader();
      const controls = await reader.decodeFromConstraints(
        { audio: false, video: { facingMode: { ideal: 'environment' } } },
        this.video().nativeElement,
        (result) => {
          if (result) {
            this.finish(result.getText());
          }
        }
      );
      if (this.destroyed) {
        controls.stop();
        return;
      }
      this.controls = controls;
      this.state.set('scanning');
      this.scheduleOcr(0);
    } catch (error) {
      const name = (error as { name?: string } | null)?.name;
      this.unavailable(
        name === 'NotAllowedError' || name === 'SecurityError'
          ? 'scan.denied'
          : name === 'NotFoundError' || name === 'OverconstrainedError'
            ? 'scan.noCamera'
            : 'scan.failed'
      );
    }
  }

  async onPhoto(event: Event): Promise<void> {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0];
    input.value = '';
    if (!file) {
      return;
    }
    this.message.set('');
    const url = URL.createObjectURL(file);
    try {
      const reader = await this.createReader();
      const result = await reader.decodeFromImageUrl(url);
      this.finish(result.getText());
    } catch {
      // ZXing misses some perfectly clear QR codes, so try a second QR decoder before giving up.
      const qrText = await this.readQrFromImage(url);
      if (qrText !== null) {
        this.finish(qrText);
        return;
      }
      // No QR code or barcode in the photo: try reading printed text.
      const candidates = await this.readTextFromImage(url);
      if (candidates.length > 0) {
        await this.finishOcr(candidates);
      } else {
        this.message.set(this.i18n.t('scan.noCode'));
      }
    } finally {
      URL.revokeObjectURL(url);
    }
  }

  /** Second opinion for photos: jsQR reads some QR codes that the ZXing detector cannot. */
  private async readQrFromImage(url: string): Promise<string | null> {
    try {
      const image = new Image();
      image.src = url;
      await image.decode();
      const canvas = document.createElement('canvas');
      canvas.width = image.naturalWidth;
      canvas.height = image.naturalHeight;
      const context = canvas.getContext('2d', { willReadFrequently: true });
      if (!context) {
        return null;
      }
      context.drawImage(image, 0, 0);
      const { default: jsQR } = await import('jsqr');
      const data = context.getImageData(0, 0, canvas.width, canvas.height);
      return jsQR(data.data, data.width, data.height)?.data ?? null;
    } catch {
      return null;
    }
  }

  private async getOcrWorker() {
    if (!this.ocrWorker) {
      // tesseract.js is a CommonJS module: depending on the bundler, createWorker is on the
      // module itself or on its default export.
      const module = (await import('tesseract.js')) as typeof import('tesseract.js') & {
        default?: typeof import('tesseract.js');
      };
      const createWorker = module.createWorker ?? module.default!.createWorker;
      const base = (path: string) => new URL(path, document.baseURI).href;
      const worker = await createWorker('eng', 1, {
        workerPath: base('ocr/worker.min.js'),
        corePath: base('ocr/core'),
        langPath: base('ocr/lang'),
        gzip: true
      });
      await worker.setParameters({
        tessedit_char_whitelist: 'ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789',
        tessedit_pageseg_mode: '6' as never
      });
      if (this.destroyed) {
        void worker.terminate();
        throw new Error('closed');
      }
      this.ocrWorker = worker;
    }
    return this.ocrWorker;
  }

  /** Reads the printed code from the middle of the camera picture, about twice a second. */
  private scheduleOcr(delay: number): void {
    this.ocrTimer = setTimeout(() => void this.ocrFrame(), delay);
  }

  private async ocrFrame(): Promise<void> {
    if (this.destroyed || this.done) {
      return;
    }
    try {
      const video = this.video().nativeElement;
      if (video.videoWidth > 0) {
        const worker = await this.getOcrWorker();
        const sx = video.videoWidth * 0.1;
        const sy = video.videoHeight * 0.25;
        const sw = video.videoWidth * 0.8;
        const sh = video.videoHeight * 0.5;
        const canvas = document.createElement('canvas');
        canvas.width = Math.min(900, Math.round(sw));
        canvas.height = Math.round((sh / sw) * canvas.width);
        canvas.getContext('2d')?.drawImage(video, sx, sy, sw, sh, 0, 0, canvas.width, canvas.height);
        const { data } = await worker.recognize(this.ocrUpsideDown ? rotateHalfTurn(canvas) : canvas);
        const candidates = ocrCodeCandidates(data.text);
        const code = candidates[0] ?? null;
        if (!code) {
          // Nothing readable this way up: try the other way up on the next frame.
          this.ocrUpsideDown = !this.ocrUpsideDown;
        }
        // Accept a code only when two readings in a row agree, to avoid misreads.
        if (code && code === this.lastOcrCode) {
          await this.finishOcr(candidates);
          return;
        }
        this.lastOcrCode = code;
      }
    } catch (error) {
      // OCR is a bonus on top of QR/barcode reading; keep scanning if it cannot run.
      console.warn('Text reading (OCR) failed', error);
    }
    this.scheduleOcr(350);
  }

  private async readTextFromImage(url: string): Promise<string[]> {
    try {
      const worker = await this.getOcrWorker();
      const image = new Image();
      image.src = url;
      await image.decode();
      const canvas = document.createElement('canvas');
      canvas.width = image.naturalWidth;
      canvas.height = image.naturalHeight;
      canvas.getContext('2d')?.drawImage(image, 0, 0);
      const upright = ocrCodeCandidates((await worker.recognize(canvas)).data.text);
      if (upright.length > 0) {
        return upright;
      }
      // A label photographed upside down: read the picture turned by 180 degrees.
      return ocrCodeCandidates((await worker.recognize(rotateHalfTurn(canvas))).data.text);
    } catch (error) {
      console.warn('Text reading (OCR) failed', error);
      return [];
    }
  }

  /**
   * OCR can misread a character, so prefer the reading that matches a registered drone;
   * otherwise show the best reading and let the user correct it.
   */
  private async finishOcr(candidates: string[]): Promise<void> {
    if (this.done) {
      return;
    }
    this.done = true;
    this.controls?.stop();
    if (this.ocrTimer) {
      clearTimeout(this.ocrTimer);
    }
    const checks = candidates.slice(0, 16).map((code) =>
      this.drones.getByCode(code).pipe(
        map(() => code),
        catchError(() => of(null))
      )
    );
    const found = (await firstValueFrom(forkJoin(checks))).find((code) => code !== null);
    this.done = false;
    this.finish(found ?? candidates[0]);
  }

  private finish(text: string): void {
    if (this.done) {
      return;
    }
    this.done = true;
    this.controls?.stop();
    this.controls = null;
    if (this.ocrTimer) {
      clearTimeout(this.ocrTimer);
    }
    this.message.set('');
    this.pending.set(extractDroneCode(text) ?? (text.trim().split(/\r?\n/)[0] ?? '').slice(0, 50));
    setTimeout(() => document.getElementById('scanned-code')?.focus());
  }

  confirm(event: Event): void {
    event.preventDefault();
    const code = (this.pending() ?? '').trim();
    if (!code) {
      return;
    }
    this.scanned.emit(code);
  }

  async scanAgain(): Promise<void> {
    this.pending.set(null);
    this.message.set('');
    this.done = false;
    this.lastOcrCode = null;
    this.state.set('starting');
    await this.startCamera();
  }

  private unavailable(messageKey: string): void {
    this.state.set('unavailable');
    this.message.set(this.i18n.t(messageKey));
  }
}
