impl Quest {
    /// A new crossing, or a replacement for the route the walkers just saw.
    fn floor_redraw(&mut self, cols: usize, rows: usize, level: Difficulty, half: u8, previous: &[bool]) -> Vec<bool> {
        let most = if level == Difficulty::Easy { 1 } else { 2 };
        let (minimum, attempts) = match level {
            Difficulty::Easy | Difficulty::Normal => (0, 17),
            Difficulty::Hard => (if half == 0 { 6 } else { 8 }, 128),
        };
        let mut safe = vec![false; cols * rows];
        for _ in 0..attempts {
            safe.fill(false);
            let mut col = self.random(cols);
            for row in safe.chunks_exact_mut(cols) {
                let start = col;
                col = self.random(cols).clamp(start.saturating_sub(most), start + most);
                row[start.min(col)..=start.max(col)].fill(true);
            }
            if safe != previous && (minimum == 0 || floor_side_steps(&safe, cols) >= minimum) {
                return safe;
            }
        }

        // Bound the work even on custom, smaller grids. Preserve the ordinary
        // vertical fallback, but on Hard force a bend between single-tile rows.
        safe.fill(false);
        if level == Difficulty::Hard {
            let reach = (cols - 1).min(2);
            let mut col = 0;
            for (i, row) in safe.chunks_exact_mut(cols).enumerate() {
                if i % 2 == 1 && i + 1 < rows {
                    row[..=reach].fill(true);
                    col = reach - col;
                } else {
                    row[col] = true;
                }
            }
            if safe == previous {
                for row in safe.chunks_exact_mut(cols) {
                    row.reverse();
                }
            }
        } else {
            let col = (0..cols).find(|c| (0..rows).any(|r| !previous[r * cols + c])).unwrap_or(0);
            for row in safe.chunks_exact_mut(cols) {
                row[col] = true;
            }
        }
        safe
    }
}

/// Adjacent safe spans overlap. Walking every lit board would count optional
/// detours. Keep the interval of columns reachable with the fewest side steps.
/// Where it misses the next span, only the gap to its nearest end is compulsory.
fn floor_side_steps(safe: &[bool], cols: usize) -> usize {
    let (mut left, mut right) = (0usize, cols - 1);
    let mut steps = 0;
    for row in safe.chunks_exact(cols) {
        let first = row.iter().position(|&s| s).unwrap();
        let last = row.iter().rposition(|&s| s).unwrap();
        steps += first.saturating_sub(right) + left.saturating_sub(last);
        left = left.clamp(first, last);
        right = right.clamp(first, last);
    }
    steps
}

#[cfg(test)]
mod floor_path_tests {
    use super::*;

    // Independently try every legal entry and exit on each row, including
    // skipping bends by walking straight through overlapping safe spans.
    fn shortest(safe: &[bool]) -> usize {
        let mut costs = [0usize; 7];
        for row in safe.chunks_exact(7) {
            costs = std::array::from_fn(|out| {
                (0..7usize)
                    .filter(|&entry| row[entry.min(out)..=entry.max(out)].iter().all(|&s| s))
                    .map(|entry| costs[entry].saturating_add(entry.abs_diff(out)))
                    .min()
                    .unwrap_or(usize::MAX)
            });
        }
        *costs.iter().min().unwrap()
    }

    #[test]
    fn hard_floor_requires_real_bends_on_both_crossings_and_retries() {
        let mut quest = Quest::new(0, 1435);
        let mut previous = Vec::new();
        for (half, minimum) in [(0, 6), (1, 8)] {
            for _ in 0..512 {
                let safe = quest.floor_redraw(7, 12, Difficulty::Hard, half, &previous);
                assert_ne!(safe, previous);
                let steps = shortest(&safe);
                assert_eq!(steps, floor_side_steps(&safe, 7));
                assert!(steps >= minimum && steps < usize::MAX);
                previous = safe;
            }
        }
    }

    #[test]
    fn even_the_hard_floor_fallback_is_distinct_and_winding() {
        // A stuck zero seed draws a straight column on every attempt.
        let mut quest = Quest::default();
        let first = quest.floor_path(7, 12, Difficulty::Hard, 0);
        let next = quest.floor_redraw(7, 12, Difficulty::Hard, 1, &first);
        assert_ne!(first, next);
        assert_eq!(shortest(&first), 10);
        assert_eq!(shortest(&next), 10);
    }
}
