//! Find localized new detail on a sparse grid. Do not treat global light
//! shifts, a moving face, or a single door edge as an object proposal.
use std::slice;
const W: usize = 640;
const COLS: usize = W / 12;
#[derive(Clone, Copy, Default)]
struct Tile {
    changed: i32,
    horizontal: i32,
    vertical: i32,
}
fn delta(a: &[u8], i: usize, b: &[u8], j: usize) -> i32 {
    (0..3)
        .map(|c| a[i + c].abs_diff(b[j + c]) as i32)
        .max()
        .unwrap()
}
fn propose(a: &[u8], bg: &[u8], h: usize, params: [i32; 8]) -> [i32; 4] {
    let [fx, fy, fw, fh, px, py, threshold, depth] = params;
    let rows = h / 12;
    let mut grid = [Tile::default(); COLS * COLS];
    let mut changed = 0;
    for y in (3..rows * 12 - 3).step_by(3) {
        for x in (3..COLS * 12 - 3).step_by(3) {
            let i = 4 * (y * W + x);
            if delta(a, i, bg, i) < threshold {
                continue;
            }
            changed += 1;
            let tile = &mut grid[y / 12 * COLS + x / 12];
            tile.changed += 1;
            let novel = |d| {
                let edge = delta(a, i - d, a, i + d);
                edge >= threshold && edge >= delta(bg, i - d, bg, i + d) + 8
            };
            if novel(12) {
                tile.horizontal += 1;
            }
            if novel(12 * W) {
                tile.vertical += 1;
            }
        }
    }
    let mut best = [0; 4];
    if changed > rows as i32 * COLS as i32 * 9 {
        return best;
    }
    let mut high = 0;
    for y in 1..rows - 1 {
        for x in 1..COLS - 1 {
            let cx = (12 * x + 6) as i32;
            let cy = (12 * y + 6) as i32;
            if fw > 0 && cx >= fx && cx < fx + fw && cy >= fy && cy < fy + fh {
                continue;
            }
            let mut t = Tile::default();
            let mut support = 0;
            for j in y - 1..=y + 1 {
                for k in x - 1..=x + 1 {
                    let r = grid[j * COLS + k];
                    t.changed += r.changed;
                    t.horizontal += r.horizontal;
                    t.vertical += r.vertical;
                    support += (r.horizontal + r.vertical >= 2) as i32;
                }
            }
            let both = t.horizontal.min(t.vertical);
            let edges = t.horizontal + t.vertical;
            if t.changed < 13 || support < 3 || both < 3 || edges < 12 {
                continue;
            }
            if depth == 0 && (both < 7 || edges < 26 || support < 5 || t.changed < 25) {
                continue;
            }
            let close = px > 0 && (cx - px).abs() < 44 && (cy - py).abs() < 44;
            let rank = edges + 2 * both + support * 3 + if close { 45 } else { 0 };
            if rank > high {
                high = rank;
                best = [cx - 18, cy - 18, 36, 36];
            }
        }
    }
    best
}
#[no_mangle]
pub unsafe extern "C" fn df_object(
    a: *const u8,
    b: *const u8,
    len: i32,
    h: i32,
    p: *const [i32; 8],
    out: *mut [i32; 4],
) -> i32 {
    if !(160..=640).contains(&h)
        || len != 640 * h * 4
        || a.is_null()
        || b.is_null()
        || p.is_null()
        || out.is_null()
    {
        return 0;
    }
    let result = propose(
        slice::from_raw_parts(a, len as usize),
        slice::from_raw_parts(b, len as usize),
        h as usize,
        *p,
    );
    *out = result;
    (result[2] > 0) as i32
}
#[test]
fn foreground_guards() {
    let bg = vec![22u8; 640 * 360 * 4];
    let mut a = vec![54u8; bg.len()];
    let mut p = [0, 0, 0, 0, 0, 0, 16, 1];
    assert_eq!(propose(&a, &bg, 360, p), [0; 4]);
    a.clone_from(&bg);
    for y in 0..360 {
        for x in 400..410 {
            a[4 * (640 * y + x)] = 200;
        }
    }
    assert_eq!(propose(&a, &bg, 360, p), [0; 4]);
    for y in 161..191 {
        for x in 88..141 {
            a[4 * (640 * y + x)] = if (x / 5 + y / 5) % 2 == 0 { 50 } else { 78 };
        }
    }
    let hit = propose(&a, &bg, 360, p);
    assert!(hit[2] > 0 && hit[0] < 140);
    p[..4].copy_from_slice(&[40, 115, 140, 120]);
    assert_eq!(propose(&a, &bg, 360, p), [0; 4]);
    assert_eq!(propose(&a, &a, 360, p), [0; 4]);
}
