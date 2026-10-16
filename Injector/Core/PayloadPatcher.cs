using System.IO;
using dnlib.DotNet;
using dnlib.DotNet.Emit;

namespace AliceInCradleHack.Injector.Core
{
    /// <summary>
    /// Rewrites the payload assembly in memory before injection.
    /// </summary>
    public static class PayloadPatcher
    {
        private const string MainFolderTypeName = "AliceInCradleHack.utils.client.MainFolder";
        private const string GetMainFolderMethodName = "GetMainFolder";

        /// <summary>
        /// Replaces the body of AliceInCradleHack.utils.client.MainFolder.GetMainFolder()
        /// with a single `return mainFolder;`, so the payload resolves its base directory
        /// to the injector's directory without any on-disk handoff file.
        /// </summary>
        public static byte[] PatchMainFolder(byte[] rawAssembly, string mainFolder)
        {
            using (ModuleDefMD module = ModuleDefMD.Load(rawAssembly))
            {
                TypeDef type = module.Find(MainFolderTypeName, false);
                if (type == null)
                    throw new InjectorException($"Type {MainFolderTypeName} not found in payload.");

                MethodDef method = type.FindMethod(GetMainFolderMethodName);
                if (method == null)
                    throw new InjectorException($"Method {MainFolderTypeName}.{GetMainFolderMethodName}() not found in payload.");

                var body = new CilBody();
                body.Instructions.Add(OpCodes.Ldstr.ToInstruction(mainFolder));
                body.Instructions.Add(OpCodes.Ret.ToInstruction());
                method.Body = body;

                using (var output = new MemoryStream())
                {
                    module.Write(output);
                    return output.ToArray();
                }
            }
        }
    }
}
