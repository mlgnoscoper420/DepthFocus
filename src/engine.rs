//! C ABI for the in-process device adapter. All buffers are blittable,
//! pinned by the caller for the duration of the call and never retained.
use crate::detail::detail;
use std::slice;

#[no_mangle]
pub extern "C" fn df_version() -> i32 {
    9
}

// Display-only midtone curve. The source buffer is also used for focus scoring.
#[no_mangle]
pub unsafe extern "C" fn df_preview(src: *const u8, dst: *mut u8, len: i32, lift: i32) {
    if src.is_null() || dst.is_null() || len <= 0 || len % 4 != 0 {
        return;
    }
    let mut table = [0u8; 256];
    let gain = (lift.clamp(-100, 100) as f64 / 50.).exp2();
    for (i, v) in table.iter_mut().enumerate() {
        let x = i as f64;
        *v = (255. * gain * x / (255. + (gain - 1.) * x)).round() as u8;
    }
    let input = slice::from_raw_parts(src, len as usize);
    let output = slice::from_raw_parts_mut(dst, len as usize);
    for (a, b) in input.chunks_exact(4).zip(output.chunks_exact_mut(4)) {
        for c in 0..3 {
            b[c] = table[a[c] as usize];
        }
        b[3] = a[3];
    }
}

#[test]
fn preview_preserves_input_and_endpoints() {
    let src = [0, 52, 255, 234];
    let mut dst = [0; 4];
    unsafe {
        df_preview(src.as_ptr(), dst.as_mut_ptr(), 4, 50);
        assert_eq!(dst, [0, 86, 255, 234]);
        df_preview(src.as_ptr(), dst.as_mut_ptr(), 4, -50);
        assert!(dst[1] < 52);
        df_preview(src.as_ptr(), dst.as_mut_ptr(), 4, 0);
        assert_eq!(dst, src);
    }
}

#[no_mangle]
pub unsafe extern "C" fn df_detail(
    p: *const u8,
    len: i32,
    w: i32,
    h: i32,
    x: i32,
    y: i32,
    rw: i32,
    rh: i32,
    gray: i32,
) -> f64 {
    if p.is_null() || len <= 0 || w < 9 || h < 9 {
        return 0.0;
    }
    let a = slice::from_raw_parts(p, len as usize);
    let roi = [x, y, rw, rh];
    if gray != 0 {
        detail::<1>(a, w as usize, h as usize, roi)
    } else {
        detail::<4>(a, w as usize, h as usize, roi)
    }
}

#[no_mangle]
pub unsafe extern "C" fn df_depth(p: *const u16, len: i32, x: i32, y: i32) -> i32 {
    if p.is_null() || len < 512 * 424 || !(0..512).contains(&x) || !(0..424).contains(&y) {
        return 0;
    }
    let frame = slice::from_raw_parts(p, 512 * 424);
    let mut region = [0_u16; 23 * 23];
    let mut n = 0;
    for j in (y - 11).max(0)..=(y + 11).min(423) {
        for i in (x - 11).max(0)..=(x + 11).min(511) {
            let mm = frame[(j * 512 + i) as usize];
            if (500..=4500).contains(&mm) {
                region[n] = mm;
                n += 1;
            }
        }
    }
    if n < 80 {
        return 0;
    }
    *region[..n].select_nth_unstable(n / 2).1 as i32
}

#[no_mangle]
pub unsafe extern "C" fn df_axis(x: i32, y: i32, z: i32, p: *const [i32; 6]) -> i32 {
    let Some(&[dx, dy, dz, tilt, yaw, pitch]) = p.as_ref() else {
        return 0;
    };
    let (st, ct) = (tilt as f64).to_radians().sin_cos();
    let (sy, cy) = (yaw as f64).to_radians().sin_cos();
    let (sp, cp) = (pitch as f64).to_radians().sin_cos();
    let right = x as f64 + 25.4 * dx as f64;
    let up = y as f64 * ct - z as f64 * st + 25.4 * dy as f64;
    let forward = y as f64 * st + z as f64 * ct - 25.4 * dz as f64;
    ((right * sy + forward * cy) * cp + up * sp).round_ties_even() as i32
}

// Piecewise linear interpolation in inverse distance (diopters).
#[no_mangle]
pub unsafe extern "C" fn df_lens(
    mm: f64,
    low: i32,
    high: i32,
    step: i32,
    p: *const i32,
    len: i32,
) -> i32 {
    if !mm.is_finite()
        || mm <= 0.0
        || step < 1
        || low > high
        || p.is_null()
        || len < 4
        || len % 2 != 0
    {
        return low;
    }
    let points = slice::from_raw_parts(p, len as usize);
    let mut v = points[1] as f64;
    for pair in points.windows(4).step_by(2) {
        let (a, b) = (pair[0] as f64, pair[2] as f64);
        if mm <= a {
            break;
        }
        v = pair[3] as f64;
        if mm <= b {
            let t = (mm.recip() - a.recip()) / (b.recip() - a.recip());
            v = pair[1] as f64 + t * (v - pair[1] as f64);
            break;
        }
    }
    let count = (high as i64 - low as i64) / step as i64;
    let index = ((v - low as f64) / step as f64).round_ties_even() as i64;
    (low as i64 + index.clamp(0, count) * step as i64) as i32
}

#[no_mangle]
pub unsafe extern "C" fn df_reach(
    mm: f64,
    low: i32,
    high: i32,
    step: i32,
    p: *const i32,
    len: i32,
) -> i32 {
    let basis = df_lens(mm, low, high, step, p, len);
    if !mm.is_finite() || p.is_null() || len < 4 || len % 2 != 0 || step < 1 || high <= low {
        return basis;
    }
    let pairs = slice::from_raw_parts(p, len as usize);
    let tail = &pairs[pairs.len() - 2..];
    let far = tail[0] as f64;
    if mm <= far || far < 150.0 {
        return basis;
    }
    // Use a well-separated pair. Never extend by more than 6% of lens travel.
    for pair in pairs.chunks_exact(2).rev().skip(1) {
        let near = pair[0] as f64;
        if near < 150. || far - near < 150. || pair[1] == tail[1] {
            continue;
        }
        let slope = (tail[1] as f64 - pair[1] as f64) / (far.recip() - near.recip());
        let range = high as f64 - low as f64;
        let extra =
            (slope * (mm.min(far + 900.).recip() - far.recip())).clamp(-range * 0.06, range * 0.06);
        let i = ((basis as f64 + extra - low as f64) / step as f64).round_ties_even() as i64;
        return (low as i64 + i.clamp(0, (high as i64 - low as i64) / step as i64) * step as i64)
            as i32;
    }
    basis
}

#[no_mangle]
pub extern "C" fn df_confirmed(base: f64, candidate: f64) -> i32 {
    (candidate.is_finite() && candidate >= 2.0 && candidate > base * 1.035 + 0.05) as i32
}

// Bounded online regression. The caller owns one zero-initialized block per
// camera. Each 25 mm bin holds mean and error in hundredths of a motor step,
// plus a capped weight. Prediction uses index -1 as the read-only operation.
#[no_mangle]
pub unsafe extern "C" fn df_peak(p: *mut [[i32; 3]; 401], mm: f64, index: i32) -> i32 {
    let Some(bins) = p.as_mut() else { return -1 };
    if !(150.0..=10000.0).contains(&mm) {
        return if index < 0 { -1 } else { 0 };
    }
    let bin = (mm / 25.0).round_ties_even() as usize;
    if !(6..=400).contains(&bin) {
        return if index < 0 { -1 } else { 0 };
    }
    let [mean, err, count] = bins[bin];
    if index < 0 {
        return if count >= 3 && err <= 75 {
            (mean as f64 / 100.0).round_ties_even() as i32
        } else {
            -1
        };
    }
    if index > 10_000_000 {
        return 0;
    }
    let value = index * 100;
    let new = if count == 0 {
        [value, 0, 1]
    } else {
        let weight = (count + 1).min(6);
        let delta = value - mean;
        // Limit the effect of one outlier but retain its full error for confidence.
        let update = if count >= 3 {
            delta.clamp(-600, 600)
        } else {
            delta
        };
        let next = mean + (update as f64 / weight as f64).round_ties_even() as i32;
        let error = ((err as f64 * (weight - 1) as f64 + delta.abs() as f64) / weight as f64)
            .round_ties_even() as i32;
        [next, error, weight]
    };
    let changed = new != bins[bin];
    bins[bin] = new;
    changed as i32
}
// Direct drive requires stronger evidence than a proposed local search.
#[no_mangle]
pub unsafe extern "C" fn df_trusted(
    p: *const [[i32; 3]; 401],
    mm: f64,
    base: i32,
    steps: i32,
) -> i32 {
    let Some(bins) = p.as_ref() else { return -1 };
    if !(150.0..=10000.0).contains(&mm) || !(0..=steps).contains(&base) {
        return -1;
    }
    let [mean, err, n] = bins[(mm / 25.0).round_ties_even() as usize];
    let index = (mean as f64 / 100.0).round_ties_even() as i32;
    if (4..=6).contains(&n)
        && (0..=60).contains(&err)
        && (0..=steps).contains(&index)
        && (index - base).abs() <= ((steps as f64 * 0.03).floor() as i32).max(1)
    {
        index
    } else {
        -1
    }
}

#[cfg(test)]
mod tests {
    use super::*;
    #[test]
    fn depth_and_geometry() {
        unsafe {
            let mut a = vec![0u16; 512 * 424];
            assert_eq!(df_depth(a.as_ptr(), a.len() as i32, 0, 0), 0);
            a.fill(1200);
            a[0] = 3000;
            assert_eq!(df_depth(a.as_ptr(), a.len() as i32, 0, 0), 1200);
            assert_eq!(df_axis(0, 0, 1000, &[0, 0, 0, 30, 30, 0]), 750);
        }
    }
    #[test]
    fn calibrated_curve() {
        unsafe {
            let c = [800, 160, 1200, 95, 2000, 40];
            for (z, lens) in [(100, 160), (960, 130), (1200, 95), (2500, 40)] {
                assert_eq!(df_lens(z as f64, 0, 255, 5, c.as_ptr(), 6), lens);
            }
        }
    }
    #[test]
    fn far_depth() {
        unsafe {
            let c = [990, 437, 1680, 427];
            for (z, lens) in [(1600, 428), (1700, 427), (1800, 426)] {
                assert_eq!(df_reach(z as f64, 0, 1023, 1, c.as_ptr(), 4), lens);
            }
            let reversed = [850, 40, 1200, 130];
            assert_eq!(df_reach(2500., 0, 255, 5, reversed.as_ptr(), 4), 145);
            let flat = [950, 427, 1140, 427];
            assert_eq!(df_reach(1800., 0, 1023, 1, flat.as_ptr(), 4), 427);
        }
    }
    #[test]
    fn direct_drive() {
        unsafe {
            let mut model = [[0; 3]; 401];
            for _ in 0..4 {
                assert_eq!(df_trusted(&model, 800., 460, 1023), -1);
                df_peak(&mut model, 800., 462);
            }
            assert_eq!(df_trusted(&model, 800., 460, 1023), 462);
            assert_eq!(df_trusted(&model, 800., 400, 1023), -1);
            assert_eq!(df_trusted(&model, 825., 460, 1023), -1);
            assert_eq!(df_trusted(&model, f64::NAN, 460, 1023), -1);
            df_peak(&mut model, 800., 490);
            assert_eq!(df_trusted(&model, 800., 460, 1023), -1);
            assert!(model[32][0] <= 46320);
        }
    }
    #[test]
    fn peak_learning() {
        unsafe {
            let mut model = [[0; 3]; 401];
            for _ in 0..3 {
                df_peak(&mut model, 800.0, 12);
            }
            assert_eq!(df_peak(&mut model, 800.0, -1), 12);
            assert_eq!(df_peak(&mut model, 850.0, -1), -1);
            df_peak(&mut model, 800.0, 22);
            assert_eq!(df_peak(&mut model, 800.0, -1), -1);
        }
    }
}
