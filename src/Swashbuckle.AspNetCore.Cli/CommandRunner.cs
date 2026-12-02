namespace Swashbuckle.AspNetCore.Cli;

internal class CommandRunner(string commandName, string commandDescription, TextWriter output)
{
    private readonly Dictionary<string, string> _argumentDescriptors = [];
    private readonly Dictionary<string, OptionDescriptor> _optionDescriptors = [];
    private Func<IDictionary<string, string>, Task<int>> _runFunc = (_) => Task.FromResult(1);
    private readonly List<CommandRunner> _subRunners = [];
    private readonly TextWriter _output = output;

    public string CommandName { get; private set; } = commandName;

    public string CommandDescription { get; private set; } = commandDescription;

    public int UsageErrorExitCode { get; set; } = 1;

    public void Argument(string name, string description)
    {
        _argumentDescriptors.Add(name, description);
    }

    public void Option(string name, string description, bool isFlag = false)
    {
        AddOption(name, new OptionDescriptor { Description = description, IsFlag = isFlag });
    }

    public void RequiredOption(string name, string description)
    {
        AddOption(name, new OptionDescriptor { Description = description, IsRequired = true });
    }

    public void OnRun(Func<IDictionary<string, string>, Task<int>> runFunc)
    {
        _runFunc = runFunc;
    }

    public void SubCommand(string name, string description, Action<CommandRunner> configAction)
    {
        var runner = new CommandRunner($"{CommandName} {name}", description, _output);
        configAction(runner);
        _subRunners.Add(runner);
    }

    public async Task<int> RunAsync(IEnumerable<string> args)
    {
        if (args.Any())
        {
            var subRunner = _subRunners.FirstOrDefault(r => r.CommandName.Split(' ').Last() == args.First());
            if (subRunner != null) return await subRunner.RunAsync(args.Skip(1));
        }

        if (_subRunners.Count != 0 || !TryParseArgs(args, out IDictionary<string, string> namedArgs))
        {
            PrintUsage();
            return UsageErrorExitCode;
        }

        return await _runFunc(namedArgs);
    }

    private void AddOption(string name, OptionDescriptor descriptor)
    {
        if (!name.StartsWith("--"))
        {
            throw new ArgumentException("name of option must begin with --");
        }

        _optionDescriptors.Add(name, descriptor);
    }

    private bool TryParseArgs(IEnumerable<string> args, out IDictionary<string, string> namedArgs)
    {
        namedArgs = new Dictionary<string, string>();
        var argsQueue = new Queue<string>(args);

        // Process options first
        while (argsQueue.Count != 0 && argsQueue.Peek().StartsWith("--"))
        {
            // Ensure it's a known option
            var name = argsQueue.Dequeue();
            if (!_optionDescriptors.TryGetValue(name, out OptionDescriptor optionDescriptor))
            {
                return false;
            }

            // If it's not a flag, ensure it's followed by a corresponding value
            if (!optionDescriptor.IsFlag && (argsQueue.Count == 0 || argsQueue.Peek().StartsWith("--")))
            {
                return false;
            }

            namedArgs.Add(name, (!optionDescriptor.IsFlag ? argsQueue.Dequeue() : null));
        }

        foreach (var entry in _optionDescriptors)
        {
            if (entry.Value.IsRequired && !namedArgs.ContainsKey(entry.Key))
            {
                return false;
            }
        }

        // Process required args - ensure corresponding values are provided
        foreach (var name in _argumentDescriptors.Keys)
        {
            if (argsQueue.Count == 0 || argsQueue.Peek().StartsWith("--"))
            {
                return false;
            }
            namedArgs.Add(name, argsQueue.Dequeue());
        }

        return argsQueue.Count == 0;
    }

    private void PrintUsage()
    {
        if (_subRunners.Count != 0)
        {
            // List sub commands
            _output.WriteLine(CommandDescription);
            _output.WriteLine("Commands:");
            foreach (var runner in _subRunners)
            {
                var shortName = runner.CommandName.Split(' ').Last();
                if (shortName.StartsWith('_'))
                {
                    continue; // convention to hide commands
                }

                _output.WriteLine($"  {shortName}:  {runner.CommandDescription}");
            }
            _output.WriteLine();
        }
        else
        {
            // Usage for this command
            var requiredOptions = _optionDescriptors
                .Where(entry => entry.Value.IsRequired)
                .Select(entry => $"{entry.Key} <value>");
            var hasOptionalOptions = _optionDescriptors.Any(entry => !entry.Value.IsRequired);
            var optionsParts = requiredOptions.Concat(hasOptionalOptions ? ["[options]"] : []);
            var argParts = _argumentDescriptors.Keys.Select(name => $"[{name}]");
            var signatureParts = optionsParts.Concat(argParts);
            _output.WriteLine($"Usage: {CommandName} {string.Join(" ", signatureParts)}");
            _output.WriteLine();

            // Arguments
            foreach (var entry in _argumentDescriptors)
            {
                _output.WriteLine($"{entry.Key}:");
                _output.WriteLine($"  {entry.Value}");
                _output.WriteLine();
            }

            // Options
            if (_optionDescriptors.Count != 0)
            {
                _output.WriteLine("options:");
                foreach (var entry in _optionDescriptors)
                {
                    var requiredSuffix = entry.Value.IsRequired ? " (required)" : "";
                    _output.WriteLine($"  {entry.Key}:  {entry.Value.Description}{requiredSuffix}");
                }
                _output.WriteLine();
            }
        }
    }

    private struct OptionDescriptor
    {
        public string Description;
        public bool IsFlag;
        public bool IsRequired;
    }
}
