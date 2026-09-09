using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using BH.GamePlayer.Models.Audio;
using BH.GamePlayer.Utils;
using BH.Shared.Primitives;
using NUnit.Framework;

namespace BH.GamePlayer.Tests
{
    // ELEVEN EFFECTS, FIFTY-NINE PARAMETERS, AND ONE SHAPE REPEATED FOR EVERY ONE OF THEM: is this
    // field different from its rule default - if so mark its bit and push its value, if not push the
    // default. `AudioMath` writes that out by hand per field, because the fields have no common
    // type, and the two lines belonging to one field sit thirty lines apart. Three ways to get it
    // wrong, all silent:
    //
    //   A FIELD PUSHED WITHOUT ITS BIT never reaches the mixer at all - `SetOverrides` walks the
    //     mask, so the value sits in the struct and is read by nothing.
    //   A BIT SET WITHOUT ITS FIELD pushes whatever the previous track left in that slot.
    //   A WRONG INDEX writes another effect's parameter, which is audible and untraceable.
    //
    // WHAT THIS SWEEPS IS THE STATE NOBODY LOOKS AT: a track whose effect the author never touched.
    // Every DSP slot on a LevelTrack starts null and is read as the SDK's own default instance (see
    // the SDK's CLAUDE.md on LevelTrackEffects), so that state runs through these methods on every
    // frame of every level - and it must produce an entirely empty mask. One field whose "default"
    // here disagrees with the rule constant the SDK ships turns every untouched track into an
    // overridden one, permanently, for every player.
    //
    // The methods are discovered rather than listed: an effect added to the family is swept the day
    // it is written, which is the whole point of a sweep over a table this repetitive.

    /// <summary> AudioMath's eleven GetAudioXxx: an untouched effect marks nothing, and a moved
    /// field marks exactly its own bit. </summary>
    public class AudioEffectMaskTests
    {
        private const string Prefix = "GetAudio";

        private static IEnumerable<MethodInfo> Getters() => typeof(AudioMath)
            .GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Where(method => method.Name.StartsWith(Prefix, StringComparison.Ordinal))
            .Where(method => method.GetParameters().Length == 3)
            .OrderBy(method => method.Name, StringComparer.Ordinal);

        /// <summary> The state an effect is in before an author has touched it: built from the SDK
        /// model's own parameterless constructor, which is what a null DSP slot reads as. </summary>
        private static object UntouchedState(Type stateType)
        {
            var constructor = stateType.GetConstructors()
                .FirstOrDefault(candidate => candidate.GetParameters().Length == 1);

            Assert.IsNotNull(constructor, $"{stateType.Name} has no (model) constructor to build from");

            var modelType = constructor!.GetParameters()[0].ParameterType;
            var model = Activator.CreateInstance(modelType);

            return constructor.Invoke(new[] { model });
        }

        private static string Report(List<string> failures)
        {
            var builder = new StringBuilder();
            builder.Append(failures.Count).Append(" effect(s) failed:");
            foreach (var failure in failures) builder.Append('\n').Append("  ").Append(failure);
            return builder.ToString();
        }

        // THE ONE THIS FILE EXISTS FOR.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AnUntouchedEffect_MarksNothingAtAll()
        {
            var failures = new List<string>();
            var swept = 0;

            foreach (var getter in Getters())
            {
                var stateType = getter.GetParameters()[0].ParameterType.GetElementType();
                Assert.IsNotNull(stateType, $"{getter.Name}'s first parameter is not by reference");

                var arguments = new[]
                {
                    UntouchedState(stateType),
                    (object)default(AudioProperties),
                    default(FixedBitArray64),
                };

                getter.Invoke(null, arguments);
                swept++;

                var mask = (FixedBitArray64)arguments[2];
                if (mask.None()) continue;

                failures.Add($"{getter.Name} marked {SetBits(mask).Count} parameter(s) on an effect " +
                             "nobody has touched - every track in every level pushes them forever");
            }

            Assert.AreEqual(11, swept, "the effect family is not eleven any more - update this file with it");
            Assert.IsEmpty(failures, Report(failures));
        }

        // Two effects sharing a bit means one of them silently pushes the other's parameter. The
        // sweep sets every field it can reach and then compares the bit sets.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void NoTwoEffects_ClaimTheSameParameterIndex()
        {
            var owners = new Dictionary<int, string>();
            var failures = new List<string>();
            var claimed = 0;

            foreach (var getter in Getters())
            {
                var stateType = getter.GetParameters()[0].ParameterType.GetElementType();
                var state = MovedState(stateType);

                var arguments = new[] { state, (object)default(AudioProperties), default(FixedBitArray64) };
                getter.Invoke(null, arguments);

                foreach (var index in SetBits((FixedBitArray64)arguments[2]))
                {
                    claimed++;
                    if (owners.TryGetValue(index, out var owner))
                    {
                        failures.Add($"{getter.Name} and {owner} both claim parameter index {index}");
                        continue;
                    }

                    owners[index] = getter.Name;
                }
            }

            Assert.Greater(claimed, 20, "moving every field marked almost nothing - the fixture is inert");
            Assert.IsEmpty(failures, Report(failures));
        }

        // Every effect has to be able to report SOMETHING, or its whole parameter block is
        // unreachable from a level.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void EveryEffect_MarksAtLeastOneParameterWhenItsFieldsMove()
        {
            var failures = new List<string>();

            foreach (var getter in Getters())
            {
                var stateType = getter.GetParameters()[0].ParameterType.GetElementType();
                var arguments = new[]
                {
                    MovedState(stateType),
                    (object)default(AudioProperties),
                    default(FixedBitArray64),
                };

                getter.Invoke(null, arguments);

                if (((FixedBitArray64)arguments[2]).Any()) continue;
                failures.Add($"{getter.Name} marks nothing even with every field moved");
            }

            Assert.IsEmpty(failures, Report(failures));
        }

        // Every numeric field pushed off the untouched value, so whatever each one's own default is,
        // it is not this. The state is a struct of scalars, so writing them by reflection needs no
        // knowledge of which effect it is.
        private static object MovedState(Type stateType)
        {
            var state = UntouchedState(stateType);

            foreach (var field in stateType.GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                var current = field.GetValue(state);

                object moved = current switch
                {
                    float value => value + 13.5f,
                    int value => value + 3,
                    bool value => !value,
                    _ => null,
                };

                if (moved != null) field.SetValue(state, moved);
            }

            return state;
        }

        private static List<int> SetBits(FixedBitArray64 mask)
        {
            var indexes = new List<int>();

            for (var index = 0; index < 64; index++)
                if (mask.Get(index)) indexes.Add(index);

            return indexes;
        }
    }
}
