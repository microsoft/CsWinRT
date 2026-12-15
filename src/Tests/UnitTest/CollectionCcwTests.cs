// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System;
using System.Collections;
using System.Collections.Generic;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Windows.Foundation;
using WindowsRuntime.InteropServices;
using WindowsRuntime.InteropServices.Marshalling;

namespace UnitTest
{
    [TestClass]
    public unsafe class CollectionCcwTests
    {
        private const int EPointer = unchecked((int)0x80004003);

        [TestMethod]
        public void DictionaryInsert_TypeKey_ValidatesOutputPointer()
        {
            ABI.System.Type key = ABI.System.TypeMarshaller.ConvertToUnmanaged(typeof(int));
            try
            {
                VerifyDictionaryInsert(new Dictionary<Type, IStringable>(), typeof(int),
                    (self, value, replaced) => ((delegate* unmanaged[MemberFunction]<void*, ABI.System.Type, void*, byte*, int>)(*(void***)self)[10])(self, key, value, replaced));
            }
            finally
            {
                ABI.System.TypeMarshaller.Dispose(key);
            }
        }

        [TestMethod]
        public void DictionaryInsert_ZeroKey_ValidatesOutputPointer()
        {
            VerifyDictionaryInsert(new Dictionary<int, IStringable>(), 0,
                (self, value, replaced) => ((delegate* unmanaged[MemberFunction]<void*, int, void*, byte*, int>)(*(void***)self)[10])(self, 0, value, replaced));
        }

        [TestMethod]
        [DataRow("key")]
        [DataRow("")]
        public void DictionaryInsert_StringKey_ValidatesOutputPointer(string key)
        {
            void* nativeKey = HStringMarshaller.ConvertToUnmanaged(key);
            try
            {
                VerifyDictionaryInsert(new Dictionary<string, IStringable>(), key,
                    (self, value, replaced) => ((delegate* unmanaged[MemberFunction]<void*, void*, void*, byte*, int>)(*(void***)self)[10])(self, nativeKey, value, replaced));
            }
            finally
            {
                HStringMarshaller.Free(nativeKey);
            }
        }

        private delegate int InsertCallback(void* self, void* value, byte* replaced);

        private static void VerifyDictionaryInsert<TKey>(
            Dictionary<TKey, IStringable> dictionary,
            TKey key,
            InsertCallback insert)
            where TKey : notnull
        {
            IStringable value = new StringableValue();
            Guid iid = WindowsRuntimeMarshal.GetIid<IDictionary<TKey, IStringable>>();
            using WindowsRuntimeObjectReferenceValue ccw = WindowsRuntimeInterfaceMarshaller<IDictionary<TKey, IStringable>>.ConvertToUnmanaged(dictionary, in iid);
            using WindowsRuntimeObjectReferenceValue nativeValue = WindowsRuntimeInterfaceMarshaller<IStringable>.ConvertToUnmanaged(value, typeof(IStringable).GUID);
            void* thisPtr = ccw.GetThisPtrUnsafe();

            Assert.AreEqual(EPointer, insert(thisPtr, nativeValue.GetThisPtrUnsafe(), null));
            Assert.AreEqual(0, dictionary.Count, "A null output pointer must not insert an entry.");

            byte replaced = 0xCC;
            Assert.AreEqual(0, insert(thisPtr, nativeValue.GetThisPtrUnsafe(), &replaced));
            Assert.AreEqual((byte)0, replaced);
            Assert.AreEqual(1, dictionary.Count);
            Assert.AreSame(value, dictionary[key]);

            // A null interface value is valid, and distinguishes replacement from an unchanged entry
            replaced = 0xCC;
            Assert.AreEqual(0, insert(thisPtr, null, &replaced));
            Assert.AreEqual((byte)1, replaced);
            Assert.AreEqual(1, dictionary.Count);
            Assert.IsNull(dictionary[key]);
        }

        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public void IndexOf_ValidatesBothOutputPointers(bool readOnly)
        {
            List<int> list = [42];
            Guid iid = readOnly
                ? WindowsRuntimeMarshal.GetIid<IReadOnlyList<int>>()
                : WindowsRuntimeMarshal.GetIid<IList<int>>();
            using WindowsRuntimeObjectReferenceValue ccw = readOnly
                ? WindowsRuntimeInterfaceMarshaller<IReadOnlyList<int>>.ConvertToUnmanaged(list, in iid)
                : WindowsRuntimeInterfaceMarshaller<IList<int>>.ConvertToUnmanaged(list, in iid);
            void* thisPtr = ccw.GetThisPtrUnsafe();
            var indexOf = (delegate* unmanaged[MemberFunction]<void*, int, uint*, byte*, int>)(*(void***)thisPtr)[readOnly ? 8 : 9];
            uint index = 0;
            byte found = 0;

            Assert.AreEqual(EPointer, indexOf(thisPtr, 42, &index, null));
            Assert.AreEqual(EPointer, indexOf(thisPtr, 42, null, &found));

            index = uint.MaxValue;
            found = 0;
            Assert.AreEqual(0, indexOf(thisPtr, 42, &index, &found));
            Assert.AreEqual(0u, index);
            Assert.AreEqual((byte)1, found);
        }

        [TestMethod]
        public void Split_ValidatesBothOutputPointers()
        {
            Dictionary<int, int> dictionary = new() { [0] = 42 };
            Guid iid = WindowsRuntimeMarshal.GetIid<IReadOnlyDictionary<int, int>>();
            using WindowsRuntimeObjectReferenceValue ccw = WindowsRuntimeInterfaceMarshaller<IReadOnlyDictionary<int, int>>.ConvertToUnmanaged(dictionary, in iid);
            void* thisPtr = ccw.GetThisPtrUnsafe();
            var split = (delegate* unmanaged[MemberFunction]<void*, void**, void**, int>)(*(void***)thisPtr)[9];
            void* first = null;
            void* second = null;

            try
            {
                Assert.AreEqual(EPointer, split(thisPtr, null, &second));
                Assert.AreEqual(EPointer, split(thisPtr, &first, null));
                Assert.AreEqual(0, split(thisPtr, &first, &second));
                Assert.AreEqual(IntPtr.Zero, (IntPtr)first);
                Assert.AreEqual(IntPtr.Zero, (IntPtr)second);
            }
            finally
            {
                WindowsRuntimeMarshal.Free(first);
                WindowsRuntimeMarshal.Free(second);
            }
        }

        private sealed class StringableValue : IStringable
        {
            public override string ToString() => "value";
        }

        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public void BindableVectorView_IndexOfNull_ReturnsWhetherNullIsPresent(bool containsNull)
        {
            IList list = new List<object> { "value" };
            if (containsNull)
            {
                list.Insert(0, null);
            }

            using WindowsRuntimeObjectReferenceValue ccw = WindowsRuntimeInterfaceMarshaller<IList>.ConvertToUnmanaged(
                list, WindowsRuntimeMarshal.GetIid<IList>());
            void* thisPtr = ccw.GetThisPtrUnsafe();
            void* view = null;
            try
            {
                Assert.AreEqual(0, ((delegate* unmanaged[MemberFunction]<void*, void**, int>)(*(void***)thisPtr)[8])(thisPtr, &view));
                var indexOf = (delegate* unmanaged[MemberFunction]<void*, void*, uint*, byte*, int>)(*(void***)view)[8];
                uint index = 0;
                byte found = 0;

                Assert.AreEqual(EPointer, indexOf(view, null, &index, null));
                Assert.AreEqual(EPointer, indexOf(view, null, null, &found));
                Assert.AreEqual(0, indexOf(view, null, &index, &found));
                Assert.AreEqual(containsNull, found != 0);
                if (containsNull)
                {
                    Assert.AreEqual(0u, index);
                }
            }
            finally
            {
                WindowsRuntimeMarshal.Free(view);
            }
        }

    }
}
