# Voice and personality roadmap

## Recommended architecture

Keep personality and speech synthesis separate:

1. **Event layer** produces facts such as timer name, temperature, and headlines.
2. **Personality renderer** converts those facts into a short line using a versioned persona profile.
3. **Speech provider** turns the final line into audio.
4. **Audio treatment** optionally adds subtle EQ, compression, or a short interface cue.

This separation lets Personal VI change voices without changing its timer/weather logic, and lets the personality evolve without granting a language model access to the operating system.

## Personality profile

A future profile should be ordinary data rather than hard-coded prompts. Useful fields include:

- name and form of address;
- warmth, formality, verbosity, and humor levels;
- preferred vocabulary and prohibited phrases;
- acknowledgement, warning, briefing, and error templates;
- pronunciation replacements;
- quiet hours and interruption priority;
- speech rate, pitch treatment, and output volume;
- sample lines used as regression tests.

Routine facts should continue to use deterministic templates. A language model can optionally rewrite a fully assembled, tool-free fact packet, but its output should be length-limited and never interpreted as a command.

## Voice paths

### 1. Windows system speech (current)

- Smallest distribution and completely local.
- Supports selecting an installed SAPI voice plus rate and volume.
- Limited emotional range and no genuinely original character voice.

This remains the reliable fallback.

### 2. Piper local neural speech

- Local ONNX inference suited to short announcements.
- Existing voices can be packaged with the application.
- Piper includes a training/fine-tuning pipeline and exports a custom voice to an ONNX model plus JSON configuration.
- Training a polished original voice requires clean, transcribed recordings and substantially more hardware than inference.

Project and training guide: <https://github.com/OHF-Voice/piper1-gpl> and <https://github.com/OHF-Voice/piper1-gpl/blob/main/docs/TRAINING.md>

Note that the current Piper engine is GPL-licensed. Its licensing and the individual voice model's license must be reviewed before distributing a bundled product.

### 3. Designed cloud voice

ElevenLabs Voice Design can generate a new character voice from a written description specifying qualities such as age, accent, tone, and delivery. It is the quickest path to an original expressive prototype and supports Filipino among its documented languages, but introduces API cost, latency, internet dependence, and external processing.

Documentation: <https://elevenlabs.io/docs/overview/capabilities/voices>

### 4. Consent-based voice clone

Use only recordings of the user, a contracted performer, or another person who has explicitly authorized cloning and the intended use. ElevenLabs documents instant and professional cloning; its professional flow verifies the speaker. Clear, dry recordings matter more than simply supplying more minutes.

Documentation: <https://elevenlabs.io/docs/eleven-creative/voices/voice-cloning/instant-voice-cloning>

Do not clone Mass Effect actors, reuse extracted game dialogue, or market the project as an official Mass Effect product without permission. An original “calm futuristic information terminal” voice and visual identity can evoke the interaction pattern without copying a performer or protected character.

## Suggested progression

1. Add a `SpeechProvider` boundary with Windows SAPI as the fallback.
2. Build the persona profile and deterministic message templates.
3. Audition several original voices using identical test lines.
4. Add Piper for an entirely local option or a designed cloud voice for maximum expressiveness.
5. Cache standard announcements locally and fall back to SAPI when offline.
6. Normalize loudness and test intelligibility over music, games, and speakers.

The best next milestone is the provider boundary plus persona profile. It avoids committing the application to a vendor before the desired voice has been auditioned.
