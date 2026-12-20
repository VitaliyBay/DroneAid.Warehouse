/**
 * A copy of the picture turned by 180 degrees. The text reader (OCR) only understands upright text,
 * so a label held upside down is read by trying this copy as well.
 */
export function rotateHalfTurn(source: HTMLCanvasElement): HTMLCanvasElement {
  const canvas = document.createElement('canvas');
  canvas.width = source.width;
  canvas.height = source.height;
  const context = canvas.getContext('2d');
  if (context) {
    context.translate(canvas.width, canvas.height);
    context.rotate(Math.PI);
    context.drawImage(source, 0, 0);
  }
  return canvas;
}
