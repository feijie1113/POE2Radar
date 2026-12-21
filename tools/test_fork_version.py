import unittest
from fork_version import next_version, parse, project_version, validate


class VersionTests(unittest.TestCase):
    def test_numeric_order(self):
        tags = ["v0.20.2.2", "v0.20.2.13", "v0.20.2.9", "v0.19.3.99", "v0.20.2.14-beta"]
        self.assertEqual(next_version((0, 20, 2), tags), (0, 20, 2, 14))
        self.assertEqual(next_version((0, 20, 13), tags), (0, 20, 13, 1))
        self.assertGreater(parse("v0.20.13", 3), parse("v0.20.2", 3))
        validate("v0.20.2.14", (0, 20, 2, 14), tags + ["v0.20.2.14"])
        for tag in ["v0.20.2.1", "v0.20.2.15", "v0.19.3.100"]:
            with self.assertRaises(ValueError):
                validate(tag, parse(tag, 4), tags)

    def test_strict_tags(self):
        self.assertTrue(project_version())
        for tag in ["v0.20.2", "V0.20.2.2", "v0.20.2.0", "v0.20.2.02", "v0.20.2.65535", "main"]:
            self.assertIsNone(parse(tag, 4))
        with self.assertRaises(ValueError):
            validate("v0.20.2.4", (0, 20, 2, 3), [])


if __name__ == "__main__":
    unittest.main()
