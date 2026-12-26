//! Motor-space search. The adapter waits for the motor and delivers median
//! frame scores. This module decides which positions still need measurement.
use std::slice;
const FACE: i32 = 1;
const ITEM: i32 = 2;
const CONTRAST: i32 = 3;
const ROOM: i32 = 4;

#[repr(C)]
#[derive(Default)]
pub struct Search {
    mode: i32,
    lo: i32,
    hi: i32,
    step: i32,
    base: i32,
    phase: i32,
    gap: i32,
    limit: i32,
    expansions: i32,
    near: i32,
}

impl Search {
    fn offset(&self, center: i32, units: i32) -> i32 {
        let scale = (self.hi - self.lo) as f64 / 1023.0 / self.step as f64;
        let delta = units.signum() * ((units.abs() as f64 * scale).round_ties_even() as i32).max(1);
        let index = ((center - self.lo) as f64 / self.step as f64).round_ties_even() as i32;
        self.lo + (index + delta).clamp(0, (self.hi - self.lo) / self.step) * self.step
    }
    fn offsets(&self, center: i32, units: &[i32], seen: &[i32]) -> Vec<i32> {
        let mut out = Vec::with_capacity(units.len());
        for u in units {
            let v = self.offset(center, *u);
            if !seen.contains(&v) && !out.contains(&v) {
                out.push(v)
            }
        }
        out
    }
    fn initialize(&mut self) -> Vec<i32> {
        self.phase = 0;
        self.expansions = 0;
        match self.mode {
            FACE | ITEM => {
                // Stay within 3% of the calibrated prediction for faces. A tracked
                // hand is a less precise proxy, so allow up to 6% for objects.
                let pct = if self.mode == FACE { 0.03 } else { 0.06 };
                self.limit = (((self.hi - self.lo) as f64 * pct / self.step as f64).floor() as i32)
                    .max(1)
                    * self.step;
                self.gap = (self.limit / self.step / 2).max(1) * self.step;
                let top = self.hi - (self.hi - self.lo) % self.step;
                let mut out = vec![self.base];
                for v in [
                    (self.base + self.gap).min(top),
                    (self.base - self.gap).max(self.lo),
                ] {
                    if !out.contains(&v) {
                        out.push(v)
                    }
                }
                out
            }
            CONTRAST => {
                self.gap = if self.near != 0 { 64 } else { 32 };
                self.offsets(self.base, &[0, self.gap, -self.gap], &[])
            }
            ROOM => self.offsets(self.base, &[0, 16, -16, 38, -38], &[]),
            _ => self.offsets(self.base, &[0, 18, -18, 45, -45], &[]),
        }
    }
    fn next(&mut self, winner: i32, score: f64, seen: &[i32]) -> Vec<i32> {
        if self.phase == 4 || seen.is_empty() {
            return vec![];
        }
        let edge = if seen.iter().max() == Some(&winner) {
            1
        } else if seen.iter().min() == Some(&winner) {
            -1
        } else {
            0
        };
        match self.mode {
            FACE | ITEM => loop {
                if self.phase == 0 && winner != self.base {
                    self.phase = 1
                } else {
                    self.phase = 2;
                    if self.gap <= self.step
                        || (self.mode == ITEM && self.gap <= (self.hi - self.lo) / 256)
                    {
                        return vec![];
                    }
                    self.gap = ((self.gap / self.step + 1) / 2) * self.step;
                }
                let out: Vec<_> = [winner - self.gap, winner + self.gap]
                    .into_iter()
                    .filter(|&v| {
                        v >= self.lo
                            && v <= self.hi
                            && (v - self.base).abs() <= self.limit
                            && !seen.contains(&v)
                    })
                    .collect();
                if !out.is_empty() {
                    return out;
                }
            },
            CONTRAST => {
                if self.expansions < 5 && (score < 2.0 || edge != 0) {
                    let gap = (self.gap * 2).min(1023);
                    let out = if score < 2.0 {
                        self.offsets(self.base, &[gap, -gap], seen)
                    } else {
                        self.offsets(winner, &[edge * gap], seen)
                    };
                    if !out.is_empty() {
                        self.gap = gap;
                        self.expansions += 1;
                        return out;
                    }
                }
                self.expansions = 5;
                while score >= 2.0 && self.gap > 1 {
                    self.gap /= 2;
                    let out = self.offsets(winner, &[self.gap, -self.gap], seen);
                    if !out.is_empty() {
                        return out;
                    }
                }
                vec![]
            }
            ROOM => vec![],
            _ => {
                while self.phase < 3 {
                    self.phase += 1;
                    let gap = if self.near != 0 {
                        [0, 36, 12, 3]
                    } else {
                        [0, 18, 5, 1]
                    }[self.phase as usize];
                    if self.phase == 1 && (winner == self.base || edge == 0) {
                        continue;
                    }
                    let out = if self.phase == 1 {
                        self.offsets(winner, &[edge * gap], seen)
                    } else {
                        self.offsets(winner, &[-gap, gap], seen)
                    };
                    if !out.is_empty() {
                        return out;
                    }
                }
                vec![]
            }
        }
    }
}

// Output is a pinned five-element buffer. Managed device ranges are checked
// here too, leaving headroom for offset arithmetic in either direction.
#[no_mangle]
pub unsafe extern "C" fn df_plan(
    p: *mut Search,
    winner: i32,
    score: f64,
    seen: *const i32,
    n: i32,
    out: *mut [i32; 5],
) -> i32 {
    let (Some(s), Some(dst)) = (p.as_mut(), out.as_mut()) else {
        return 0;
    };
    if s.step < 1
        || s.lo < -100_000_000
        || s.hi > 100_000_000
        || s.hi <= s.lo
        || s.step > s.hi - s.lo
        || !(s.lo..=s.hi).contains(&s.base)
        || !(s.lo..=s.hi).contains(&winner)
    {
        return 0;
    }
    let values = if n == 0 {
        s.initialize()
    } else {
        if seen.is_null() || !(1..=1024).contains(&n) {
            return 0;
        }
        s.next(winner, score, slice::from_raw_parts(seen, n as usize))
    };
    let len = values.len();
    dst[..len].copy_from_slice(&values);
    len as i32
}

#[cfg(test)]
mod tests {
    use super::*;
    #[test]
    fn bounded_search() {
        for (step, base) in [(1, 512), (5, 0), (5, 1020), (10, 150)] {
            let mut s = Search {
                mode: FACE,
                hi: 1023,
                step,
                base,
                ..Search::default()
            };
            let mut seen = s.initialize();
            for _ in 0..20 {
                let best = *seen.iter().min_by_key(|&&v| (v - 530).abs()).unwrap();
                let next = s.next(best, 25., &seen);
                if next.is_empty() {
                    break;
                }
                assert!(next.iter().all(|v| !seen.contains(v)));
                seen.extend(next);
            }
            assert!(seen
                .iter()
                .all(|&v| v >= 0 && v <= 1023 && v % step == 0 && (v - base).abs() <= s.limit));
            if step == 1 {
                assert!(seen.contains(&530))
            }
        }
    }
    #[test]
    fn coarse_steps() {
        let s = Search {
            lo: -10,
            hi: 11,
            step: 5,
            ..Search::default()
        };
        assert_eq!(s.offsets(0, &[0, 18, -18], &[]), [0, 5, -5]);
        assert_eq!(s.offsets(10, &[0, 36, -36], &[]), [10, 5]);
    }
}
