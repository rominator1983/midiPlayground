using System.Threading.Tasks;
using System.Threading.Tasks.Dataflow;
using Commons.Music.Midi;
using Commons.Music.Midi.RtMidi;

public class Program
{
    static async Task Main(string[] args)
    {
        IMidiInput? midiInput;
        IMidiOutput? outputPort;

        var midiAccess = (IMidiAccess2)MidiAccessManager.Default;

        if (args.Length == 0)
        {
            Console.WriteLine("Please provide the NAME of the MIDI input device as an argument.");
            PrintInputPorts(midiAccess);
            return;
        }

        midiInput = await OpenInputPort(args, midiAccess);
        if (midiInput == null)
        {
            PrintInputPorts(midiAccess);
            return;
        }

        outputPort = CreateOutputPort(midiAccess);

        midiInput.MessageReceived += CreateInputMessageEventHandler(outputPort);

        Console.WriteLine("Relaying messages");

        await WaitForEnter(midiInput, outputPort);
    }

    private static EventHandler<MidiReceivedEventArgs> CreateInputMessageEventHandler(IMidiOutput outputPort)
    {
        // cpatured
        byte lastStatus = 0x00;

        return (sender, e) =>
        {
            var realData = new Span<byte>(e.Data, e.Start, e.Length);

            byte status = realData[0];
            var runningStatus = false;
            if (status < 0x80)
            {
                status = lastStatus;
                runningStatus = true;
            }
            else
                realData = realData[1..];
            
            lastStatus = status;
            var command = status >> 4;
            var channel = status & 0b1111;

            var commandString = command switch
            {
                0x8 => "OF",
                0x9 => "ON",
                0xA => "Polyphonic Key Pressure",
                0xB => "CC",
                0xC => "PC",
                0xD => "CP",
                0xE => "PB",
                _ => $"{command:X2}"
            };

            if (command == 0x0B)
                return;

            var hexData = BitConverter.ToString(realData.ToArray());
            var note = realData[0];

            if  (note == 41)
                realData[0] = 36; // convert 41 to 40

            outputPort.Send(e.Data, e.Start, e.Length, 0);

            Console.WriteLine($"{commandString} {channel} NOTE {note} | {hexData}");
            // Console.WriteLine($"{e.Start} {e.Length}");
        };
    }

    private static async Task WaitForEnter(IMidiInput midiInput, IMidiOutput outputPort)
    {
        Console.ReadLine();
        if (outputPort != null)
            await outputPort.CloseAsync();
        if (midiInput != null)
            await midiInput.CloseAsync();
    }

    private static void PrintInputPorts(IMidiAccess2 midiAccess)
    {
        foreach (var device in midiAccess.Inputs)
            Console.WriteLine($"Input Device - ID: {device.Id} Name: {device.Name} Manufacturer: {device.Manufacturer}");
    }

    private static IMidiOutput CreateOutputPort(IMidiAccess2 midiAccess)
    {
        var portCreator = midiAccess.ExtensionManager.GetInstance<MidiPortCreatorExtension>();
        IMidiOutput? virtualPort;
        virtualPort = portCreator.CreateVirtualInputSender(new MidiPortCreatorExtension.PortCreatorContext
        {
            Manufacturer = "E-Drum-Filter",
            ApplicationName = "E-Drum-Filter",
            PortName = "E-Drum-Filter"
        });
        return virtualPort;
    }

    private static async Task<IMidiInput?> OpenInputPort(string[] args, IMidiAccess2 midiAccess)
    {
        var inputPort = midiAccess.Inputs.FirstOrDefault(x => x.Name == args[0]);

        if (inputPort == null)
            return null;

        return await midiAccess.OpenInputAsync(inputPort.Id);
    }
}
