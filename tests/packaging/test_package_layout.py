import importlib.util
from pathlib import Path
import tempfile
import unittest
import zipfile


ROOT = Path(__file__).resolve().parents[2]
SPEC = importlib.util.spec_from_file_location("verify_packages", ROOT / "scripts/verify-packages.py")
VERIFIER = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(VERIFIER)


class PackageLayoutTests(unittest.TestCase):
    def setUp(self):
        self.temporary = tempfile.TemporaryDirectory(prefix="flowonrails-layout-")
        self.addCleanup(self.temporary.cleanup)
        self.directory = Path(self.temporary.name)
        self.pack("FlowOnRails", "0.4.0")
        self.pack("FlowOnRails.Analysis", "0.4.0")
        self.pack("FlowOnRails.AspNetCore", "0.2.0")

    def pack(self, package, version, engine=b"same engine", extra_engine=False, destination=None):
        framework = "netstandard2.0" if package == "FlowOnRails.Analysis" else "net10.0"
        files = {"README.md": b"guide", f"lib/{framework}/{package}.dll": b"runtime",
                 f"lib/{framework}/{package}.xml": b"docs"}
        dependencies = ""
        frameworks = ""
        if package == "FlowOnRails":
            for name in ("Analysis", "Analyzers", "CodeFixes"):
                files[f"analyzers/dotnet/cs/FlowOnRails.{name}.dll"] = engine if name == "Analysis" else b"tool"
            files["buildTransitive/FlowOnRails.props"] = b"props"
        elif package == "FlowOnRails.Analysis":
            files[f"lib/{framework}/{package}.dll"] = engine
            dependencies = '<dependency id="Microsoft.CodeAnalysis.CSharp" version="5.0.0" />'
        else:
            files["analyzers/dotnet/cs/FlowOnRails.AspNetCore.Generators.dll"] = b"http tools"
            dependencies = '<dependency id="FlowOnRails" version="0.4.0" />'
            frameworks = '<frameworkReference name="Microsoft.AspNetCore.App" />'
            if extra_engine:
                files["analyzers/dotnet/cs/FlowOnRails.Analysis.dll"] = engine

        manifest = f"""<package><metadata><id>{package}</id><version>{version}</version>
          <license type="expression">MIT</license><dependencies>{dependencies}</dependencies>
          <frameworkReferences>{frameworks}</frameworkReferences></metadata></package>"""
        target = (destination or self.directory) / f"{package}.{version}.nupkg"
        with zipfile.ZipFile(target, "w") as archive:
            archive.writestr(f"{package}.nuspec", manifest)
            for name, contents in files.items():
                archive.writestr(name, contents)
        return target

    def test_satellite_uses_the_base_engine_without_shipping_a_second_copy(self):
        self.assertEqual("0.2.0", VERIFIER.inspect_packages(self.directory)["FlowOnRails.AspNetCore"])

    def test_duplicate_satellite_engine_is_rejected_even_if_bytes_match(self):
        self.pack("FlowOnRails.AspNetCore", "0.2.0", extra_engine=True)
        with self.assertRaisesRegex(RuntimeError, "Unexpected assemblies"):
            VERIFIER.inspect_packages(self.directory)

    def test_current_release_set_requires_the_standalone_api_to_match_the_base_build(self):
        self.pack("FlowOnRails.Analysis", "0.4.0", engine=b"other engine")
        with self.assertRaisesRegex(RuntimeError, "same Analysis build"):
            VERIFIER.inspect_packages(self.directory)

    def test_cross_version_feed_changes_only_the_base_and_preserves_the_satellite_binary(self):
        other = self.directory / "other"
        other.mkdir()
        override = self.pack("FlowOnRails", "0.4.1", engine=b"next engine", destination=other)
        output = self.directory / "feed"
        version = VERIFIER.prepare_base_override(self.directory, override, output)
        self.assertEqual("0.4.1", version)
        self.assertEqual({"FlowOnRails.0.4.1.nupkg", "FlowOnRails.AspNetCore.0.2.0.nupkg",
                          "FlowOnRails.Analysis.0.4.0.nupkg"}, {path.name for path in output.iterdir()})
        satellite = "FlowOnRails.AspNetCore.0.2.0.nupkg"
        self.assertEqual((self.directory / satellite).read_bytes(), (output / satellite).read_bytes())

    def test_an_api_package_cannot_be_used_as_the_base_override(self):
        with self.assertRaisesRegex(RuntimeError, "must be a FlowOnRails package"):
            VERIFIER.prepare_base_override(self.directory, self.directory / "FlowOnRails.Analysis.0.4.0.nupkg",
                                           self.directory / "feed")


if __name__ == "__main__":
    unittest.main()
