import { rotateHalfTurn } from './scan-image';

describe('rotateHalfTurn', () => {
  function canvasWithTopLeftRedPixel(): HTMLCanvasElement {
    const canvas = document.createElement('canvas');
    canvas.width = 4;
    canvas.height = 2;
    const context = canvas.getContext('2d')!;
    context.fillStyle = '#fff';
    context.fillRect(0, 0, 4, 2);
    context.fillStyle = '#f00';
    context.fillRect(0, 0, 1, 1);
    return canvas;
  }

  function pixel(canvas: HTMLCanvasElement, x: number, y: number): number[] {
    return Array.from(canvas.getContext('2d')!.getImageData(x, y, 1, 1).data);
  }

  it('turns the picture upside down and keeps its size', () => {
    const rotated = rotateHalfTurn(canvasWithTopLeftRedPixel());

    expect(rotated.width).toBe(4);
    expect(rotated.height).toBe(2);
    expect(pixel(rotated, 3, 1)).toEqual([255, 0, 0, 255]);
    expect(pixel(rotated, 0, 0)).toEqual([255, 255, 255, 255]);
  });

  it('does not change the original', () => {
    const original = canvasWithTopLeftRedPixel();

    rotateHalfTurn(original);

    expect(pixel(original, 0, 0)).toEqual([255, 0, 0, 255]);
  });

  it('gives the original back after two turns', () => {
    const twice = rotateHalfTurn(rotateHalfTurn(canvasWithTopLeftRedPixel()));

    expect(pixel(twice, 0, 0)).toEqual([255, 0, 0, 255]);
  });
});
