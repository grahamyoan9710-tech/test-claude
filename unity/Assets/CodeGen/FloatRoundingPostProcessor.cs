using System.Collections.Generic;
using System.IO;
using Mono.Cecil;
using Mono.Cecil.Cil;
using Unity.CompilationPipeline.Common.Diagnostics;
using Unity.CompilationPipeline.Common.ILPostProcessing;

namespace ClashHorizon.CodeGen
{
    // Unity runs this on each assembly it compiles, in the editor and for the builds (only assemblies named Unity.*.CodeGen can).
    public sealed class FloatRoundingPostProcessor : ILPostProcessor
    {
        public override ILPostProcessor GetInstance() => this;
        public override bool WillProcess(ICompiledAssembly a) => a.Name == "ClashHorizon.Core";

        public override ILPostProcessResult Process(ICompiledAssembly a)
        {
            var resolver = new DefaultAssemblyResolver();
            foreach (var r in a.References) resolver.AddSearchDirectory(Path.GetDirectoryName(r));
            var module = ModuleDefinition.ReadModule(new MemoryStream(a.InMemoryAssembly.PeData), new ReaderParameters
            {
                AssemblyResolver = resolver, ReadSymbols = true, SymbolReaderProvider = new PortablePdbReaderProvider(),
                SymbolStream = new MemoryStream(a.InMemoryAssembly.PdbData),
            });
            FloatRounding.Apply(module);
            MemoryStream pe = new MemoryStream(), pdb = new MemoryStream();
            module.Write(pe, new WriterParameters { WriteSymbols = true, SymbolWriterProvider = new PortablePdbWriterProvider(), SymbolStream = pdb });
            return new ILPostProcessResult(new InMemoryAssembly(pe.ToArray(), pdb.ToArray()), new List<DiagnosticMessage>());
        }
    }
}
