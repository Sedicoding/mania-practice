#include "MinaCalc.h"

#include <cstdint>
#include <vector>

extern "C"
{
    struct MinaCalcNote
    {
        uint32_t notes;
        float rowTime;
    };

    // Returns 1 on success, 0 when the input is unusable.
    // out must point to at least 8 floats.
    // Skillset order matches Etterna: Overall, Stream, Jumpstream, Handstream,
    // Stamina, JackSpeed, Chordjack, Technical.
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
            input.reserve(static_cast<size_t>(count));

            for (int i = 0; i < count; ++i) {
                // MinaCalc requires strictly increasing row times and does its own
                // keycount/row validation.
                if (i > 0 && notes[i].rowTime <= notes[i - 1].rowTime)
                    continue;
                if (notes[i].notes == 0)
                    continue;
                input.push_back(NoteInfo{ notes[i].notes, notes[i].rowTime });
            }

            if (input.size() <= 1)
                return 0;

            Calc calc;
            std::vector<float> result = MinaSDCalc(input, rate, goal, keycount, &calc);

            for (int i = 0; i < 8; ++i) {
                out[i] = i < static_cast<int>(result.size()) ? result[static_cast<size_t>(i)] : 0.F;
            }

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
