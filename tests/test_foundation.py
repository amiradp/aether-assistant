"""Verify the documented solution and dependency boundaries."""

from pathlib import Path
import unittest
import xml.etree.ElementTree as ET


ROOT = Path(__file__).resolve().parents[1]


class FoundationTests(unittest.TestCase):
    def test_solution_projects_and_references_exist(self):
        solution = ET.parse(ROOT / "Assistant.slnx")
        projects = solution.findall(".//Project")
        self.assertTrue(projects)
        for project in projects:
            project_path = ROOT / project.attrib["Path"]
            with self.subTest(project=project_path):
                self.assertTrue(project_path.is_file())
                for reference in ET.parse(project_path).findall(".//ProjectReference"):
                    self.assertTrue((project_path.parent / reference.attrib["Include"]).is_file())

    def test_domain_has_no_project_dependencies(self):
        project = ROOT / "src/Desktop/Assistant.Domain/Assistant.Domain.csproj"
        self.assertEqual(ET.parse(project).findall(".//ProjectReference"), [])

    def test_application_only_depends_on_domain(self):
        project = ROOT / "src/Desktop/Assistant.Application/Assistant.Application.csproj"
        references = ET.parse(project).findall(".//ProjectReference")
        self.assertEqual(len(references), 1)
        self.assertEqual(Path(references[0].attrib["Include"]).name, "Assistant.Domain.csproj")


if __name__ == "__main__":
    unittest.main()
