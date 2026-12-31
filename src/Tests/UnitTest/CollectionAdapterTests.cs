using System;
using System.Collections.Generic;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using WindowsRuntime.InteropServices;

namespace UnitTest
{
    [TestClass]
    public class CollectionAdapterTests
    {
        [TestMethod]
        [DataRow("ALPHA", true, 0u)]
        [DataRow("BETA", true, 1u)]
        [DataRow("beta", true, 1u)]
        [DataRow("missing", false, 0u)]
        public void TestIListIndexOfUsesCollectionSearch(string value, bool expectedFound, uint expectedIndex)
        {
            var list = new CaseInsensitiveList { "alpha", "beta" };

            bool found = IListAdapter<string>.IndexOf(list, value, out uint index);

            Assert.AreEqual(expectedFound, found);
            Assert.AreEqual(expectedIndex, index);
            Assert.AreEqual(1, list.IndexOfCallCount);
            Assert.AreEqual(0, list.IndexerReadCount);
        }

        private sealed class CaseInsensitiveList : List<string>, IList<string>
        {
            public int IndexOfCallCount { get; private set; }

            public int IndexerReadCount { get; private set; }

            int IList<string>.IndexOf(string item)
            {
                IndexOfCallCount++;

                return FindIndex(value => StringComparer.OrdinalIgnoreCase.Equals(value, item));
            }

            string IList<string>.this[int index]
            {
                get
                {
                    IndexerReadCount++;

                    return this[index];
                }
                set => this[index] = value;
            }
        }
    }
}
