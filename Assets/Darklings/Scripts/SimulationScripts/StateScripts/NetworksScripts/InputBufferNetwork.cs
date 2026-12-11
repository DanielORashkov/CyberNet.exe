using System;
using System.IO;

/// <summary>
/// The last buttons (triggers) and directions (sequences) a fighter pressed, as two rings.
/// CyberNet: a move takes the press it starts from out of the buffer (Find, then Use), so a press that comes a moment
/// too early waits for its turn and none counts twice. A press that is used up or too old has frame 0.
/// </summary>
[Serializable]
public struct InputBufferNetwork
{
    /// <summary>Groups of buttons to look for.</summary>
    public const int Attacks = 1 << (int)InputEnum.Light | 1 << (int)InputEnum.Medium | 1 << (int)InputEnum.Heavy;
    public const int Throws = 1 << (int)InputEnum.Throw;
    public const int Dashes = 1 << (int)InputEnum.ForwardDash | 1 << (int)InputEnum.BackDash;
    public const int Bursts = 1 << (int)InputEnum.Assist;
    public const int AnyButton = ~0;

    /// <summary>No press is of any use after this many fight frames; looking back stops here.</summary>
    private const int Forgotten = 60;

    public InputItemNetwork[] triggers;
    public InputItemNetwork[] sequences;
    public int indexTrigger;
    public int indexSequence;

    public void Serialize(BinaryWriter bw)
    {
        bw.Write(indexTrigger);
        bw.Write(indexSequence);
        for (int i = 0; i < triggers.Length; ++i)
            triggers[i].Serialize(bw);
        for (int i = 0; i < sequences.Length; ++i)
            sequences[i].Serialize(bw);
    }

    public void Deserialize(BinaryReader br)
    {
        indexTrigger = br.ReadInt32();
        indexSequence = br.ReadInt32();
        for (int i = 0; i < triggers.Length; ++i)
            triggers[i].Deserialize(br);
        for (int i = 0; i < sequences.Length; ++i)
            sequences[i].Deserialize(br);
    }

    public void AddTrigger(InputItemNetwork inputItem)
    {
        if (inputItem.sequence)
        {
            indexSequence++;
            if (indexSequence >= sequences.Length)
                indexSequence = 0;
            sequences[indexSequence] = inputItem;
        }
        else
        {
            indexTrigger++;
            if (indexTrigger >= triggers.Length)
                indexTrigger = 0;
            triggers[indexTrigger] = inputItem;
        }
    }

    public InputItemNetwork CurrentSequence() => sequences[indexSequence];
    public InputItemNetwork CurrentTrigger() => triggers[indexTrigger];

    /// <summary>The newest unused press of these buttons, if it is at most this many fight frames old; else -1.</summary>
    public readonly int Find(int buttons, int frames)
    {
        for (int i = indexTrigger; IsRecent(triggers[i]); i = Before(i, triggers.Length))
            if (triggers[i].frame != 0 && (buttons & 1 << (int)triggers[i].inputEnum) != 0)
                return GameSimulation.FramesStatic - triggers[i].frame <= frames ? i : -1;
        return -1;
    }

    /// <summary>A move starts from this press: it and everything pressed before it is done with.</summary>
    public void Use(int index)
    {
        for (int i = index; IsRecent(triggers[i]); i = Before(i, triggers.Length))
        {
            triggers[i].frame = 0;
            triggers[i].pressed = false;
        }
    }

    /// <summary>A press that still counts now goes on counting as new (while a dash has to finish first).</summary>
    public void KeepFresh(int buttons, int frames)
    {
        int index = Find(buttons, frames);
        if (index >= 0)
            triggers[index].frame = GameSimulation.FramesStatic;
    }

    /// <summary>The move that used the newest press was cut off before it did anything: the press counts again.</summary>
    public void GiveBack(InputEnum button, int frames)
    {
        InputItemNetwork press = triggers[indexTrigger];
        if (press.inputEnum == button && press.frame == 0 && GameSimulation.FramesStatic - press.time <= frames)
            triggers[indexTrigger].frame = press.time;
    }

    /// <summary>Has a move already started from the newest press of this button, if it came after this fight frame?</summary>
    public readonly bool WasUsed(InputEnum button, int since)
    {
        for (int i = indexTrigger; IsRecent(triggers[i]) && triggers[i].time > since; i = Before(i, triggers.Length))
            if (triggers[i].inputEnum == button)
                return triggers[i].frame == 0;
        return false;
    }

    /// <summary>Was a jump tapped within this many fight frames, with no down after it? Also gives its left or right.</summary>
    public readonly bool FindJump(int frames, out int x)
    {
        x = 0;
        for (int i = indexSequence; IsRecent(sequences[i]); i = Before(i, sequences.Length))
        {
            int y = InputDirectionTypes.GetDirectionValue(sequences[i].inputEnum).y;
            if (y < 0 || sequences[i].frame == 0 || GameSimulation.FramesStatic - sequences[i].frame > frames)
                return false;
            if (y > 0)
            {
                x = InputDirectionTypes.GetDirectionValue(sequences[i].inputEnum).x;
                return true;
            }
        }
        return false;
    }

    /// <summary>He jumps now: a tap from before must not make him jump again.</summary>
    public void UseJump()
    {
        for (int i = indexSequence; IsRecent(sequences[i]); i = Before(i, sequences.Length))
            sequences[i].frame = 0;
    }

    /// <summary>The end of a fight frame: presses get older.</summary>
    public void Age()
    {
        for (int i = indexTrigger; IsRecent(triggers[i]); i = Before(i, triggers.Length))
        {
            if (triggers[i].frame < GameSimulation.FramesStatic)
                triggers[i].pressed = false;
            if (triggers[i].frame + FightTiming.ChainPress < GameSimulation.FramesStatic)
                triggers[i].frame = 0;
        }
    }

    private static bool IsRecent(InputItemNetwork item)
    {
        int age = GameSimulation.FramesStatic - item.time;
        return item.time > 0 && age >= 0 && age <= Forgotten;
    }
    private static int Before(int index, int length) => index == 0 ? length - 1 : index - 1;
};