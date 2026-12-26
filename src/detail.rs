//! Grain-aware luminance scoring. All processing is confined to borrowed
//! camera memory. Neither an image copy nor a heap histogram is required.
pub fn detail<const STRIDE: usize>(pixels: &[u8], w: usize, h: usize, roi: [i32; 4]) -> f64 {
    let [x, y, width, height] = roi;
    let left = x.max(2) as usize;
    let top = y.max(2) as usize;
    let right = (x.saturating_add(width).max(0) as usize).min(w.saturating_sub(2));
    let bottom = (y.saturating_add(height).max(0) as usize).min(h.saturating_sub(2));
    if right < left + 5
        || bottom < top + 5
        || w.checked_mul(h)
            .and_then(|n| n.checked_mul(STRIDE))
            .is_none_or(|n| n > pixels.len())
    {
        return 0.0;
    }
    let luma = |i: usize| {
        let p = i * STRIDE;
        if STRIDE == 1 {
            pixels[p] as i32
        } else {
            (pixels[p] as i32 + 2 * pixels[p + 1] as i32 + pixels[p + 2] as i32) >> 2
        }
    };
    let n = ((right - left) * (bottom - top)) as f64;
    let jump = (n / 2048.0).sqrt().ceil() as usize;
    let mut histogram = [0u32; 511];
    let mut count = 0;
    for j in (top..bottom).step_by(jump) {
        for i in (left..right).step_by(jump) {
            let k = j * w + i;
            let mixed =
                (luma(k) - luma(k + 1) - luma(k + w) + luma(k + w + 1)).unsigned_abs() as usize;
            histogram[mixed] += 1;
            count += 1;
        }
    }
    // The median magnitude of the four-pixel difference is 1.349 sigma
    // for independent Gaussian grain. Axis-aligned straight edges cancel.
    let mut cumulative = 0;
    let median = histogram
        .iter()
        .position(|v| {
            cumulative += v;
            cumulative * 2 >= count
        })
        .unwrap_or(0);
    let noise = median as f64 / 1.349;
    let floor = (0.75 * 4.3 * 4.3 * noise * noise).max(64.0);
    let (mut grad, mut fine, mut sum, mut sq) = (0.0, 0.0, 0.0, 0.0);
    for j in top..bottom {
        for i in left..right {
            let k = j * w + i;
            let (c, l, r, u, d) = (luma(k), luma(k - 1), luma(k + 1), luma(k - w), luma(k + w));
            let (ul, ur, dl, dr) = (
                luma(k - w - 1),
                luma(k - w + 1),
                luma(k + w - 1),
                luma(k + w + 1),
            );
            let gx = ur + dr - ul - dl + 2 * (r - l);
            let gy = dl + dr - ul - ur + 2 * (d - u);
            let energy = (gx * gx + gy * gy) as f64 / 16.0;
            if energy > floor {
                let lap = (2 * (l + r + u + d) - ul - ur - dl - dr - 4 * c).abs();
                let wide =
                    (4 * c - luma(k - 2) - luma(k + 2) - luma(k - 2 * w) - luma(k + 2 * w)).abs();
                grad += (energy - floor).min(16000.0);
                fine += (wide - 10 - lap).clamp(0, 150) as f64;
            }
            sum += c as f64;
            sq += (c * c) as f64;
        }
    }
    let variance = (sq / n - (sum / n).powi(2)).max(0.0);
    ((grad / n).sqrt() + 1.6 * fine / n) / (1.0 + variance / 900.0).sqrt()
}

#[cfg(test)]
mod tests {
    use super::*;
    #[test]
    fn edge_and_grain() {
        let mut a = [128; 6400];
        let mut seed = 7_u32;
        for c in &mut a {
            seed = seed.wrapping_mul(1664525).wrapping_add(1013904223);
            *c = 96 + (seed >> 26) as u8;
        }
        let score = |a: &[u8]| detail::<1>(a, 80, 80, [-2, -2, 84, 84]);
        assert!(score(&a) < 2.0);
        for (i, c) in a.iter_mut().enumerate() {
            *c = if i / 8 % 2 == 0 { *c - 60 } else { *c + 60 };
        }
        assert!(score(&a) > 5.0);
        assert_eq!(score(&a[..1024]), 0.0);
    }
}
