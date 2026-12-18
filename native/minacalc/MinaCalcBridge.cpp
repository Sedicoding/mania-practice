#include "MinaCalc.h"

#include <algorithm>
#include <cmath>
#include <cstdint>
#include <vector>

extern "C"
{
    struct MinaCalcNote
    {
        uint32_t notes;
        float rowTime;
        // Duration in seconds of the longest hold starting on this row (0 for tap-only rows).
        float holdDuration;
    };

    // Returns 1 on success, 0 when the input is unusable.
    // out must point to at least 10 floats.
    // 0..7: Overall, Stream, Jumpstream, Handstream, Stamina, JackSpeed, Chordjack, Technical
    // 8: LN rating (MinaCalc scale, derived from overall + LN pressure)
    // 9: LN pressure (0..1.5)
    __declspec(dllexport) int minacalc_calc(
      const MinaCalcNote* notes,
      int count,
      unsigned keycount,
      float rate,
      float goal,
      float* out)
    {
        if (notes == nullptr || out == nullptr || count <= 0)
            return 0;

        try {
            std::vector<NoteInfo> input;
            std::vector<float> holdDurations;
            input.reserve(static_cast<size_t>(count));
            holdDurations.reserve(static_cast<size_t>(count));

            for (int i = 0; i < count; ++i) {
                if (i > 0 && notes[i].rowTime <= notes[i - 1].rowTime)
                    continue;
                if (notes[i].notes == 0)
                    continue;
                input.push_back(NoteInfo{ notes[i].notes, notes[i].rowTime });
                holdDurations.push_back(notes[i].holdDuration > 0.F ? notes[i].holdDuration : 0.F);
            }

            if (input.size() <= 1)
                return 0;

            Calc calc;
            std::vector<float> result = MinaSDCalc(input, rate, goal, keycount, &calc);

            for (int i = 0; i < 8; ++i) {
                out[i] = i < static_cast<int>(result.size()) ? result[static_cast<size_t>(i)] : 0.F;
            }

            // LN model: computes hold pressure from hold heads, durations, simultaneous holds and
            // hybrid play (taps while holding). The resulting LN rating stays on the MinaCalc scale.
            float lnPressure = 0.F;

            double chartSeconds = static_cast<double>(input.back().rowTime) * rate;
            if (chartSeconds < 1.0)
                chartSeconds = (60000.0 / 120.0) / 1000.0;

            struct HoldInterval {
                double start;
                double end;
            };

            std::vector<HoldInterval> holds;
            holds.reserve(input.size());

            for (size_t i = 0; i < input.size(); ++i) {
                if (holdDurations[i] <= 0.F)
                    continue;
                double start = static_cast<double>(input[i].rowTime) * rate;
                double end = start + static_cast<double>(holdDurations[i]) / std::max(0.1f, rate);
                holds.push_back(HoldInterval{ start, end });
            }

            if (!holds.empty()) {
                std::vector<std::pair<double, int>> events;
                events.reserve(holds.size() * 2);

                for (const auto& hold : holds) {
                    events.emplace_back(hold.start, 1);
                    events.emplace_back(hold.end, -1);
                }

                std::sort(events.begin(), events.end(), [](const auto& a, const auto& b) {
                    if (a.first != b.first)
                        return a.first < b.first;
                    return a.second < b.second;
                });

                double activeSeconds = 0.0;
                double previous = events.front().first;
                int active = 0;
                int maxActive = 0;
                size_t idx = 0;

                while (idx < events.size()) {
                    double current = events[idx].first;
                    if (active > 0)
                        activeSeconds += std::max(0.0, current - previous);

                    while (idx < events.size() && std::fabs(events[idx].first - current) < 1e-6) {
                        active += events[idx].second;
                        idx++;
                    }

                    if (active > maxActive)
                        maxActive = active;
                    previous = current;
                }

                double coverage = std::clamp(activeSeconds / chartSeconds, 0.0, 1.0);
                double holdsPerSecond = static_cast<double>(holds.size()) / chartSeconds;
                double maxConcurrentNorm = std::clamp(static_cast<double>(maxActive) / 3.0, 0.0, 1.0);

                // Count taps that occur while at least one hold is active (hybrid LN pressure).
                double hybridTaps = 0.0;
                size_t holdIdx = 0;

                for (size_t i = 0; i < input.size(); ++i) {
                    if (holdDurations[i] > 0.F)
                        continue;

                    double t = static_cast<double>(input[i].rowTime) * rate;

                    while (holdIdx < holds.size() && holds[holdIdx].end <= t)
                        holdIdx++;

                    for (size_t probe = holdIdx; probe < holds.size() && holds[probe].start <= t; ++probe) {
                        if (holds[probe].start <= t && holds[probe].end > t) {
                            hybridTaps += 1.0;
                            break;
                        }
                    }
                }

                double tapCount = 0.0;
                for (size_t i = 0; i < holdDurations.size(); ++i) {
                    if (holdDurations[i] <= 0.F)
                        tapCount += 1.0;
                }

                double hybridRatio = tapCount > 0.0 ? hybridTaps / tapCount : 0.0;

                lnPressure = static_cast<float>(std::clamp(
                  0.45 * coverage +
                  0.30 * std::clamp(holdsPerSecond / 2.5, 0.0, 1.0) +
                  0.15 * maxConcurrentNorm +
                  0.10 * std::clamp(hybridRatio, 0.0, 1.0),
                  0.0,
                  1.5));

                out[8] = out[0] * (0.35F + 0.95F * lnPressure);
            } else {
                out[8] = 0.F;
            }

            out[9] = lnPressure;
            return 1;
        } catch (...) {
            return 0;
        }
    }

    __declspec(dllexport) int minacalc_version()
    {
        return GetCalcVersion();
    }
}
